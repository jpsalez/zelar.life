namespace Zelar.Api.Modules.Shifts;

/// <summary>De <c>Start</c>, que entra, a <c>End</c>, que não.</summary>
public record TimeRange(DateTimeOffset Start, DateTimeOffset End)
{
    public bool Overlaps(TimeRange other) => Start < other.End && other.Start < End;

    public bool Contains(TimeRange other) => Start <= other.Start && other.End <= End;
}
