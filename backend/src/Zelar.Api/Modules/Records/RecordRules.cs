using System.Globalization;
using Zelar.Api.Common;
using Zelar.Api.Modules.Team;

namespace Zelar.Api.Modules.Records;

public static class RecordRules
{
    private const int MaxReasonLength = 500;
    private const int MaxNoteLength = 1000;
    private const int MaxDataLength = 4000;
    private static readonly TimeSpan AuthorWindow = TimeSpan.FromHours(24);
    private static readonly TimeSpan ClockTolerance = TimeSpan.FromMinutes(5);

    public static ApiError Invalid(string message = "Confira os dados enviados.") => new(400, "validation", message);

    public static DateOnly ParseDate(string text) =>
        DateOnly.TryParseExact(text, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date)
        && IsSupported(date.Year)
            ? date
            : throw Invalid("Confira a data.");

    /// <summary>O inverso de <see cref="CareRecordResponse.TaskIdOf"/>.</summary>
    public static (Guid ItemId, DateOnly Date, TimeOnly? Time) ParseTaskId(string taskId)
    {
        var parts = taskId.Split('|');
        if (parts.Length is not (2 or 3) || !Guid.TryParse(parts[0], out var itemId))
        {
            throw Invalid();
        }

        TimeOnly? time = null;
        if (parts.Length == 3)
        {
            time = TimeOnly.TryParseExact(
                parts[2], "HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsed)
                ? parsed
                : throw Invalid();
        }

        return (itemId, ParseDate(parts[1]), time);
    }

    /// <summary>O motivo como é gravado: em "feito" é o do atraso, opcional; nos demais, obrigatório.</summary>
    public static string? ReasonFor(RecordStatus status, string? reason)
    {
        CheckLength(reason);
        if (!string.IsNullOrWhiteSpace(reason))
        {
            return reason.Trim();
        }

        return status == RecordStatus.Done ? null : throw new ApiError(409, "reason_required", "Informe o motivo.");
    }

    /// <summary>O que vale no lançamento e na correção.</summary>
    public static void Check(string? note, DateTimeOffset at, DateTimeOffset createdAt, string data)
    {
        CheckLength(note, MaxNoteLength);
        CheckLength(data, MaxDataLength);
        CheckTimes(at, createdAt);
    }

    /// <summary>A hora do fato e a do lançamento, nesta ordem.</summary>
    public static void CheckTimes(DateTimeOffset at, DateTimeOffset createdAt)
    {
        // Fora disso a conta de datas estoura.
        if (!IsSupported(at.Year) || !IsSupported(createdAt.Year))
        {
            throw Invalid("Confira a data.");
        }

        if (at > createdAt)
        {
            throw new ApiError(409, "future_time", "A hora não pode ser no futuro.");
        }
    }

    public static void CheckLength(string? text, int max = MaxReasonLength)
    {
        if (text?.Length > max)
        {
            throw Invalid($"Use até {max} caracteres.");
        }
    }

    public static void CheckRetroactive(DateTimeOffset at, DateTimeOffset createdAt, Role[] roles)
    {
        if (createdAt - at > AuthorWindow && !roles.Contains(Role.Responsible))
        {
            throw new ApiError(
                409, "retroactive_limit", "Depois de 24 horas, só quem organiza o cuidado pode fazer este lançamento.");
        }
    }

    /// <summary>
    /// "Conferir hora" (contrato 10.3). Um lançamento antigo não conta: a fila envelhece com o relógio certo.
    /// </summary>
    public static bool IsClockOff(DateTimeOffset? deviceTime, DateTimeOffset createdAt, DateTimeOffset now) =>
        createdAt - now > ClockTolerance || (deviceTime - now)?.Duration() > ClockTolerance;

    /// <summary>
    /// Uma hora à frente do servidor vale como agora: ninguém fica em turno até a data do aparelho.
    /// </summary>
    public static DateTimeOffset NotAhead(DateTimeOffset at, DateTimeOffset now) =>
        at - now > ClockTolerance ? now : at;

    /// <summary>O responsável mexe sempre; o autor, até 24 horas depois do lançamento.</summary>
    public static void CheckAuthorWindow(
        CareRecord record, Guid userId, Role[] roles, DateTimeOffset createdAt, string code)
    {
        if (roles.Contains(Role.Responsible))
        {
            return;
        }

        if (record.AuthorUserId != userId)
        {
            throw new ApiError(403, "forbidden", "Só quem registrou ou quem organiza o cuidado pode mudar este registro.");
        }

        if (createdAt - record.CreatedAt > AuthorWindow)
        {
            throw new ApiError(409, code, "Depois de 24 horas, só quem organiza o cuidado pode mudar este registro.");
        }
    }

    public static bool IsSupported(int year) => year is >= 2000 and <= 2100;
}
