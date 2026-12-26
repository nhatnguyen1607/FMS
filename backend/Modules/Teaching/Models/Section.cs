namespace Fms.Teaching.Models;

internal sealed record Session(short Weekday, short FirstPeriod, short LastPeriod, string Room);

internal sealed record SectionContent(Guid CourseId, string ClassCode, int StudentCount, string Language, string ClassType,
    IReadOnlyList<Session> Sessions);

internal sealed record SectionCourse(Guid Id, string Code, string Name, short Credits, Guid? MajorId, string? MajorName);

internal static class MajorFit
{
    internal const string Match = "MATCH";
    internal const string Mismatch = "MISMATCH";
    internal const string Unknown = "UNKNOWN";

    /// <summary>Unknown when the course names no major or the lecturer has no approved major yet.</summary>
    internal static string Compare(Guid? courseMajor, IReadOnlySet<Guid> lecturerMajors) =>
        courseMajor is not { } major || lecturerMajors.Count == 0 ? Unknown
        : lecturerMajors.Contains(major) ? Match
        : Mismatch;
}

/// <summary>Missing hours are only set when the viewer may see them; HoursVisible tells that apart from not configured.</summary>
internal sealed record SectionLecturer(Guid Id, string Name, bool InDepartment, string MajorFit, bool Overloaded,
    string? OverloadReason, bool HoursVisible, decimal? MissingHours, Clash? Clash);

internal sealed record Section(Guid Id, string ClassCode, int StudentCount, string Language, string ClassType, SectionCourse Course,
    IReadOnlyList<Session> Sessions, decimal? ConvertedHours, SectionLecturer? Lecturer)
{
    internal int WarningCount => (Lecturer?.MajorFit == MajorFit.Mismatch ? 1 : 0) + (Lecturer?.Overloaded == true ? 1 : 0) +
        (Lecturer?.Clash is null ? 0 : 1);
}

internal sealed record Clash(string ClassCode, string CourseName, string Room, short Weekday, short FirstPeriod, short LastPeriod);

internal sealed record Candidate(Guid Id, string Name, bool InDepartment, string MajorFit, bool HoursVisible, decimal? MissingHours,
    Clash? Clash);

internal sealed record AssignmentContent(Guid LecturerId, string? OverloadReason);

internal sealed record OwnSection(Guid Id, string ClassCode, int StudentCount, string Language, string ClassType, SectionCourse Course,
    IReadOnlyList<Session> Sessions, decimal? ConvertedHours, string DepartmentName, string PlanStatus);

internal sealed record OwnTeaching(IReadOnlyList<OwnSection> Sections, decimal? Quota, decimal? YearHours, decimal? MissingHours);
