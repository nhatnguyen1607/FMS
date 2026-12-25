using Npgsql;

namespace Fms.Lecturers.Interfaces;

public enum WorkloadPart
{
    Teaching,
    Thesis,
    Research,
}

/// <summary>A module whose work counts for the yearly hours of lecturers.</summary>
public interface IWorkloadSource
{
    WorkloadPart Part { get; }

    /// <summary>Only finished and approved work.</summary>
    Task<IReadOnlyList<WorkloadItem>> ReadAsync(NpgsqlConnection connection, IReadOnlyCollection<Guid> lecturerIds, short academicYear,
        CancellationToken ct);

    /// <summary>Work that could still add hours after the year is closed, in words for the Dean. Null when there is none.</summary>
    Task<string?> DescribeOpenWorkAsync(NpgsqlConnection connection, Guid facultyId, IReadOnlyCollection<Guid> lecturerIds,
        short academicYear, CancellationToken ct);
}

/// <summary>Without hours, Missing names the numbers that are not approved.</summary>
public sealed record WorkloadItem(Guid LecturerId, Guid RecordId, string Title, string Detail, decimal? Hours, IReadOnlyList<string> Missing);
