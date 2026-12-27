using Microsoft.EntityFrameworkCore;
using Zelar.Api.Common;
using Zelar.Api.Data;
using Zelar.Api.Modules.Shifts;

namespace Zelar.Api.Modules.Handoff;

/// <summary>Nas observações só mexe o dono do turno, e só enquanto ele está em andamento.</summary>
public static class HandoffShift
{
    public static async Task<Shift> OwnAsync(
        ZelarDbContext database, Guid userId, Guid patientId, Guid shiftId, CancellationToken cancellationToken)
    {
        // O turno iniciado sem internet é conhecido pelo aparelho pelo id do início.
        var shift = await database.Shifts.FirstOrDefaultAsync(
            shift => shift.PatientId == patientId && (shift.Id == shiftId || shift.StartRequestId == shiftId),
            cancellationToken) ?? throw ApiError.NotFound();
        return shift.UserId == userId
            ? shift
            : throw new ApiError(403, "forbidden", "Só quem está no turno pode mudar as observações.");
    }

    public static void RequireInProgress(Shift shift)
    {
        if (shift.StartedAt is null || shift.EndedAt is not null)
        {
            throw new ApiError(409, "shift_not_active", "Este turno não está em andamento.");
        }
    }
}
