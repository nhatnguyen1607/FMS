namespace Fms.Catalog.Interfaces;

/// <summary>Where the semesters of the school come from. FMS only receives them.</summary>
public interface ISemesterSource
{
    Task<IReadOnlyList<SchoolSemester>> ReadAsync(CancellationToken ct);
}

public sealed record SchoolSemester(string Code, DateOnly StartsOn, DateOnly EndsOn);
