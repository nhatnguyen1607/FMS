using Npgsql;

namespace Fms.Lecturers.Interfaces;

/// <summary>What the school decided about teaching hours. Everything that is missing or not approved is absent.</summary>
public interface ITeachingStandards
{
    Task<IReadOnlyList<Coefficient>> ReadCoefficientsAsync(NpgsqlConnection connection, Guid facultyId, short academicYear,
        CancellationToken ct);

    /// <summary>Has one entry for each requested lecturer.</summary>
    Task<IReadOnlyDictionary<Guid, LecturerStanding>> ReadStandingsAsync(NpgsqlConnection connection,
        IReadOnlyCollection<Guid> lecturerIds, short academicYear, CancellationToken ct);
}

/// <summary>A coefficient applies to values from Min to Max. A missing bound is open.</summary>
public sealed record Coefficient(string Code, decimal? Min, decimal? Max, decimal Value);

/// <summary>The quota is what remains after the reduction, and null when either is not known.</summary>
public sealed record LecturerStanding(decimal? TeachingQuota, IReadOnlySet<Guid> MajorIds);
