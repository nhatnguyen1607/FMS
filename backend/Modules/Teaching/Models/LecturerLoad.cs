namespace Fms.Teaching.Models;

/// <summary>The teaching of one lecturer in an academic year. A null means that the school has not configured it yet.</summary>
internal sealed record LecturerLoad(decimal? Quota, decimal? Hours, IReadOnlySet<Guid> MajorIds)
{
    // Document 04, UC-01 E2.
    private const decimal OverloadShare = 1.5m;

    internal decimal? MissingHours => Quota is { } quota && Hours is { } hours ? Math.Max(0, quota - hours) : null;
    internal bool Overloaded => Quota is { } quota && Hours is { } hours && hours > quota * OverloadShare;
}
