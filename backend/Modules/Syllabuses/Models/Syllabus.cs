namespace Fms.Syllabuses.Models;

internal static class SyllabusStatus
{
    /// <summary>Only on the list: the course has no version yet.</summary>
    internal const string None = "NONE";
    internal const string Draft = "DRAFT";
    internal const string HeadReview = "HEAD_REVIEW";
    internal const string ViceDeanReview = "VICE_DEAN_REVIEW";
    internal const string DeanReview = "DEAN_REVIEW";
    internal const string Approved = "APPROVED";
    internal const string Returned = "RETURNED";
    internal static readonly string[] All = [None, Draft, HeadReview, ViceDeanReview, DeanReview, Approved, Returned];
}

/// <summary>An outcome that students of the course reach (CLO), with the outcomes of the programmes (PLO) that it supports.</summary>
internal sealed record CourseOutcome(string Code, string Content, IReadOnlyList<Guid> Links);

internal sealed record SyllabusContent(string? ChangeNote, IReadOnlyList<CourseOutcome> Outcomes);

/// <summary>Status is the one of the open version, otherwise APPROVED or NONE. IsOutdated is about the approved version.</summary>
internal sealed record CourseSummary(Guid Id, string Code, string Name, string DepartmentName, string FacultyName, string Status,
    int? ApprovedVersion, DateTimeOffset? ApprovedAt, bool IsOutdated, DateTimeOffset? WaitingSince);

internal sealed record CoursePage(IReadOnlyList<CourseSummary> Items, int Total, int Page, int PageSize, IReadOnlyDictionary<string, int> Counts);

internal sealed record Course(Guid Id, string Code, string Name, short Credits, string DepartmentName, string FacultyName);

/// <summary>An outcome that is not current stays here because a version of the course points at it.</summary>
internal sealed record ProgramOutcome(Guid Id, string Code, string Content, bool IsCurrent);

internal sealed record CourseProgram(Guid Id, string Code, string Name, string MajorName, short FirstCohort, IReadOnlyList<ProgramOutcome> Outcomes);

/// <summary>Step is the status that an approval or a return answered.</summary>
internal sealed record HistoryStep(string Action, string? Step, string? By, DateTimeOffset At, string? Reason);

/// <summary>OutdatedLinks counts the linked programme outcomes that the school has changed or taken back since.</summary>
internal sealed record SyllabusVersion(Guid Id, int VersionNo, string Status, string? ChangeNote, string FileName, string WrittenBy,
    string? ReturnReason, DateTimeOffset Version, IReadOnlyList<CourseOutcome> Outcomes, int OutdatedLinks, IReadOnlyList<HistoryStep> History,
    SyllabusActions Can);

internal sealed record CourseDetail(Course Course, bool CanCreate, IReadOnlyList<CourseProgram> Programs, IReadOnlyList<SyllabusVersion> Versions);
