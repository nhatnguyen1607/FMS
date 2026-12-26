namespace Fms.Theses.Models;

internal sealed record CouncilSummary(Guid Id, string Name, string Status, Guid SemesterId, string SemesterCode, Guid DepartmentId,
    string DepartmentName, string FacultyName, DateTimeOffset? DefendsAt, string? Room, int Members, int Theses,
    DateTimeOffset? SubmittedAt, bool Overdue);

internal sealed record CouncilPage(List<CouncilSummary> Items, int Total, int Page, int PageSize);

internal sealed record CouncilThesis(Guid Id, string StudentCode, string StudentName, string TitleVi, string Status, Guid SupervisorId,
    string SupervisorName, string? ReviewerName, bool HasScores);

internal sealed record CouncilDetail(CouncilSummary Council, DateTimeOffset Version, string? ReviewerName, DateTimeOffset? ReviewedAt,
    string? ReviewNote, List<CouncilMember> Members, List<CouncilThesis> Theses, CouncilActions Can);

internal sealed record CouncilActions(bool Edit, bool Review, bool Reopen)
{
    internal static CouncilActions For(ThesisScope scope, CouncilSummary council, IEnumerable<CouncilThesis> theses) => new(
        scope.Leads(council.DepartmentId) && CouncilStatus.CanBeEdited(council.Status),
        scope.CanReview && council.Status == CouncilStatus.Proposed,
        scope.CanReview && council.Status == CouncilStatus.Approved && !theses.Any(thesis => thesis.HasScores));
}

internal sealed record MemberContent(Guid LecturerId, string Role);

internal sealed record CouncilContent(string Name, DateTimeOffset? DefendsAt, string? Room, MemberContent[] Members, Guid[] ThesisIds);
