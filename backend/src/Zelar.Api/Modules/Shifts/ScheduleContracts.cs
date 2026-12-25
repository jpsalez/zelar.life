using Zelar.Api.Modules.Patients;

namespace Zelar.Api.Modules.Shifts;

/// <param name="Version">Só na edição: a do turno que está na tela.</param>
/// <param name="Id">Só na criação: o do aparelho, para o turno ou, se repete, para a série.</param>
public record ShiftInput(
    Guid CaregiverId, DateTimeOffset Start, DateTimeOffset End, Repeat Repeat, DateOnly? Until = null,
    string? Note = null, bool AgreementOnFile = false, uint Version = 0, Guid? Id = null);

/// <summary>Só aquele turno, ou ele e os seguintes da série.</summary>
public enum Scope
{
    This,
    Following,
}

public record Schedule(ShiftResponse[] Shifts, TimeRange[] Gaps, CoverageData[] Coverage);

/// <summary>Um horário aberto ao cuidador, sem nome de outra pessoa (contrato 5.5).</summary>
public record OpenShift(Guid PatientId, string PatientName, DateTimeOffset Start, DateTimeOffset End);

public record Agenda(ShiftResponse[] Shifts, OpenShift[] Open);

public record ConfirmShiftRequest(Scope Scope = Scope.This);

public record DeclineShiftRequest(string? Note = null);

public record VolunteerRequest(Guid Id, DateTimeOffset Start, DateTimeOffset End);

public record ShiftRequestAnswer(bool Accept, string? Note = null);

public record ShiftRequestResponse(
    Guid Id, Guid PatientId, string PatientName, ShiftRequestStatus Status, ShiftCaregiver From,
    DateTimeOffset Start, DateTimeOffset End, DateTimeOffset CreatedAt, DateTimeOffset ExpiresAt, string? Note);

public record ExportedShiftSeries(
    Guid Id, string Caregiver, DateOnly FirstDate, TimeOnly StartTime, int DurationMinutes, Repeat Repeat,
    DateOnly? Until, string? Note, bool AgreementOnFile, string CreatedBy, DateTimeOffset CreatedAt);

/// <summary>Um turno que ficou sem ninguém, com o texto para mostrar.</summary>
public record VacatedShift(Guid Id, string Label);
