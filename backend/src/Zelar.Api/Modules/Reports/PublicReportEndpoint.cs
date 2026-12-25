using System.Threading.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Net.Http.Headers;
using Zelar.Api.Common;
using Zelar.Api.Data;
using Zelar.Api.Modules.Patients;

namespace Zelar.Api.Modules.Reports;

/// <summary>
/// O link aberto sem login. Token adulterado, link vencido ou cancelado e relatório que não existe mais respondem
/// igual, sem dizer o motivo.
/// </summary>
public static class PublicReportEndpoint
{
    private const int RequestsPerMinute = 30;

    public static void AddReportLinks(this IServiceCollection services)
    {
        services.AddSingleton<ReportLinkTokens>();
        services.AddSingleton<ReportPdfQueue>();
        // Não é o AddRateLimiter: o limitador dele nunca é descartado, e o relógio dele segura a API inteira.
        services.AddSingleton(_ => PartitionedRateLimiter.Create<string, string>(address =>
            RateLimitPartition.GetFixedWindowLimiter(address, _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = RequestsPerMinute,
                Window = TimeSpan.FromMinutes(1),
            })));
    }

    public static void MapPublicReport(this IEndpointRouteBuilder app)
    {
        // Sem a chave a API não sobe, em vez de falhar no primeiro link.
        app.ServiceProvider.GetRequiredService<ReportLinkTokens>();
        app.MapGet("/r/{token}", GetAsync).AddEndpointFilter(LimitByAddressAsync);
    }

    private static async ValueTask<object?> LimitByAddressAsync(
        EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        var http = context.HttpContext;
        using var lease = http.RequestServices.GetRequiredService<PartitionedRateLimiter<string>>()
            .AttemptAcquire(http.Connection.RemoteIpAddress?.ToString() ?? "");
        return lease.IsAcquired
            ? await next(context)
            : Results.StatusCode(StatusCodes.Status429TooManyRequests);
    }

    private static async Task<IResult> GetAsync(
        string token, ReportLinkTokens tokens, ZelarDbContext database, ReportPdfQueue queue, TimeProvider clock,
        HttpResponse response, CancellationToken cancellationToken)
    {
        response.Headers.CacheControl = "no-store";
        response.Headers["Referrer-Policy"] = "no-referrer";
        response.Headers["X-Robots-Tag"] = "noindex";
        response.Headers.XContentTypeOptions = "nosniff";
        var document = tokens.Read(token) is { } linkId
            ? await OpenAsync(database, linkId, clock.GetUtcNow(), cancellationToken)
            : null;
        if (document is null)
        {
            return Results.Text(
                "Este link não vale mais.", "text/plain; charset=utf-8",
                statusCode: StatusCodes.Status404NotFound);
        }

        var disposition = new ContentDispositionHeaderValue("inline");
        disposition.SetHttpFileName(document.FileName);
        response.Headers.ContentDisposition = disposition.ToString();
        return Results.Bytes(await ReportPdf.RenderAsync(document, queue, cancellationToken), "application/pdf");
    }

    /// <summary>Trava o paciente para o cancelamento valer já e registra o uso, sem ator.</summary>
    /// <returns>Nulo se o link não abre nada.</returns>
    private static async Task<ReportDocument?> OpenAsync(
        ZelarDbContext database, Guid linkId, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var open =
            from link in database.ReportLinks
            where link.Id == linkId && link.RevokedAt == null && link.ExpiresAt > now
            join report in database.Reports on link.ReportId equals report.Id
            where report.ReviewedAt != null && report.ExpiresAt > now
            select report;
        var patientId = await open.Select(report => (Guid?)report.PatientId)
            .SingleOrDefaultAsync(cancellationToken);
        if (patientId is not { } id)
        {
            return null;
        }

        await using var transaction = await database.Database.BeginTransactionAsync(cancellationToken);
        try
        {
            await PatientEndpoints.LockPatientAsync(database, id, cancellationToken);
        }
        // Excluído enquanto se esperava a trava.
        catch (ApiError)
        {
            return null;
        }

        var current = await open.AsNoTracking().SingleOrDefaultAsync(cancellationToken);
        if (current is null)
        {
            return null;
        }

        database.Add(new AuditEntry
        {
            PatientId = id,
            Via = AuditVia.System,
            Action = "use",
            EntityType = nameof(ReportLink),
            EntityId = linkId,
            At = now,
        });
        await database.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return ReportReview.Reviewed(current);
    }
}
