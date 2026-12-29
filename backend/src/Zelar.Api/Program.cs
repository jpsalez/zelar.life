using Microsoft.AspNetCore.Authentication.BearerToken;
using Microsoft.EntityFrameworkCore;
using Pgvector.EntityFrameworkCore;
using Zelar.Api.Common;
using Zelar.Api.Data;
using Zelar.Api.Hosting;
using Zelar.Api.Jobs;
using Zelar.Api.Modules.Assistant;
using Zelar.Api.Modules.Auth;
using Zelar.Api.Modules.Emergency;
using Zelar.Api.Modules.Handoff;
using Zelar.Api.Modules.Inbox;
using Zelar.Api.Modules.Patients;
using Zelar.Api.Modules.Plan;
using Zelar.Api.Modules.Records;
using Zelar.Api.Modules.Reports;
using Zelar.Api.Modules.Shifts;
using Zelar.Api.Modules.Shopping;
using Zelar.Api.Modules.Team;

var builder = WebApplication.CreateBuilder(args);
// O log de requisições traz o caminho, e o dos convites leva o código.
builder.Logging.AddFilter("Microsoft.AspNetCore.Hosting.Diagnostics", LogLevel.Warning);
// Em Debug o roteamento também escreve o caminho, que no link de relatório é a chave para abri-lo.
builder.Logging.AddFilter("Microsoft.AspNetCore.Routing.Matching", LogLevel.Information);
// O mesmo com os arquivos do site, que olham todo caminho e escrevem uma linha por arquivo servido.
builder.Logging.AddFilter("Microsoft.AspNetCore.StaticFiles", LogLevel.Warning);
builder.Services.AddHostedService<ProductionSettingsCheck>();
builder.Services.AddPersistedKeys();
builder.Services.AddTrustedProxies();
builder.Services.AddAppCors();
builder.Services.AddDbContext<ZelarDbContext>(options =>
    options.UseNpgsql(builder.Configuration.GetConnectionString("Zelar"), npgsql => npgsql.UseVector()));
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddApiErrors();
builder.Services.AddValidation();
// Campo ausente ou nulo num registro vira 400, não falha do servidor.
builder.Services.ConfigureHttpJsonOptions(options =>
{
    options.SerializerOptions.RespectNullableAnnotations = true;
    options.SerializerOptions.RespectRequiredConstructorParameters = true;
    options.SerializerOptions.AllowOutOfOrderMetadataProperties = true;
    options.SerializerOptions.Converters.Add(ApiJson.Enums);
    options.SerializerOptions.Converters.Add(new NullCharacterRejectingConverter());
});
builder.Services.AddAuthentication(BearerTokenDefaults.AuthenticationScheme).AddBearerToken();
builder.Services.AddAuthorization();
builder.Services.AddScoped<Sessions>();
builder.Services.AddScoped<SignInLock>();
builder.Services.AddScoped<TwoFactorCodes>();
builder.Services.AddSingleton<EmailConfirmation>();
builder.Services.AddSingleton<AuthLimit>();
builder.Services.AddExternalServices(builder.Configuration);
builder.Services.AddSingleton<EmailQueue>();
builder.Services.AddScoped<InvitationEmail>();
builder.Services.AddSingleton<IFileStore, DiskFileStore>();
builder.Services.AddSingleton<PushBell>();
builder.Services.AddSingleton<EmailBell>();
builder.Services.AddSingleton<ScheduleBell>();
builder.Services.AddSingleton<ChangeFeed>();
builder.Services.AddSingleton<ReportLimiter>();
builder.Services.AddScoped<ReportWriter>();
builder.Services.AddScoped<ReportGeneration>();
builder.Services.AddScoped<ReportResponses>();
builder.Services.AddReportLinks();
builder.Services.AddAssistant(builder.Configuration);
builder.Services.AddHostedService<ScheduledJobs>();
builder.Services.AddHostedService<DeliveryDispatcher>();
builder.Services.AddHostedService<ChangeListener>();
builder.Services.AddHostedService<EmailDispatcher>();

var app = builder.Build();
app.WarnAboutSimulatedServices();
app.UseForwardedHeaders();
app.UseApiErrors();
app.UseStaticSite();
app.UseCors();
// Explícitos para virem depois do tratamento de erros, que dá corpo ao 401.
app.UseAuthentication();
app.UseAuthorization();
app.UseConfirmedEmail();

app.MapGet("/health", async (ZelarDbContext database, CancellationToken cancellationToken) =>
    await database.Database.CanConnectAsync(cancellationToken)
        ? Results.Ok()
        : Results.StatusCode(StatusCodes.Status503ServiceUnavailable));

// Toda rota da API exige conta, salvo as marcadas como anônimas.
var api = app.MapGroup("/api/v1").RequireAuthorization();
api.MapAuth();
api.MapTwoFactor();
api.MapEmailConfirmation();
// Tudo o que não é da própria conta pode exigir o e-mail confirmado.
var care = api.MapGroup("").RequireConfirmedEmail();
care.MapPatients();
care.MapPatientData();
care.MapConsents();
care.MapTeam();
care.MapInvitations();
care.MapPlan();
care.MapContacts();
care.MapCareNotes();
care.MapRecords();
care.MapAccounts();
care.MapPhotos();
care.MapSync();
care.MapShifts();
care.MapSchedule();
care.MapHandoffs();
care.MapShopping();
care.MapInbox();
care.MapDevices();
care.MapEvents();
care.MapEmergencies();
care.MapAssistant();
care.MapFacts();
care.MapReports();
app.MapPublicReport();

app.Run();
