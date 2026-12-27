using Fms.Shared.Infrastructure;

namespace Fms.Theses.Models;

internal sealed record Person(Guid Id, string Name);

/// <summary>
/// One row of the list. The step is the first milestone that is not completed, or 5 when all are. The rate is null until the
/// draft was checked.
/// </summary>
internal sealed record ThesisSummary(Guid Id, string Status, string StudentCode, string StudentName, string TitleVi, Guid SemesterId,
    string SemesterCode, Guid DepartmentId, string DepartmentName, Guid FacultyId, string FacultyName, Person Supervisor,
    int Step, DateOnly? DueOn, bool Late, decimal? PlagiarismRate, bool BelowDefenceStandard, decimal? FinalScore);

/// <summary>How many theses wait at each milestone, before the filters by milestone, result and delay.</summary>
internal sealed record ThesisCounts(int[] Steps, int Defended, int Late, int Passed, int Failed);

internal sealed record ThesisPage(List<ThesisSummary> Items, int Total, int Page, int PageSize, ThesisCounts Counts);

internal sealed record Milestone(short Step, DateOnly DueOn, DateTimeOffset? CompletedAt, string? CompletedBy, bool Late,
    string? FileName, string? Note);

internal sealed record Scores(decimal? Supervisor, decimal? Reviewer, decimal? Council, decimal? Final);

internal sealed record CouncilMember(Guid Id, string Name, string Role);

internal sealed record ThesisCouncil(Guid Id, string Name, string Status, DateTimeOffset? DefendsAt, string? Room, List<CouncilMember> Members);

/// <summary>Another attempt of the same student.</summary>
internal sealed record Attempt(string SemesterCode, string TitleVi, string Status, string? Note);

internal sealed record ThesisDetail(ThesisSummary Thesis, string TitleEn, DateTimeOffset Version, Person? Reviewer, Scores Scores,
    List<Milestone> Milestones, ThesisCouncil? Council, List<Attempt> Attempts, ThesisActions Can);

/// <summary>The dates that the theses of the faculty already have in a semester, in the order of the milestones.</summary>
internal sealed record Deadlines(Guid SemesterId, DateOnly[] Dates, DateTimeOffset? Version);

internal sealed record ThesisOptions(List<DepartmentOption> Departments, List<Deadlines> Deadlines);

/// <summary>A student without an open or passed thesis. The last failed semester is null for a first attempt.</summary>
internal sealed record StudentChoice(Guid Id, string Code, string Name, string? FailedSemesterCode);

internal sealed record LecturerChoice(Guid Id, string Name, string? DepartmentName, int Supervising);

/// <summary>The limit is null while the school has not approved one.</summary>
internal sealed record LecturerChoices(int? Limit, List<LecturerChoice> Lecturers);
