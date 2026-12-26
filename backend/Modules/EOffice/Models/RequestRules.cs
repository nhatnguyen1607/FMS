using Fms.Shared.Http;

namespace Fms.EOffice.Models;

internal static class RequestRules
{
    internal static readonly Refusal Missing = new(404, "Không tìm thấy đơn trong phạm vi của bạn.");
    private static readonly Refusal AuthorDecision = new(403, "Bạn là người tạo đơn nên người khác phải duyệt.");
    private static readonly Refusal Closed = new(409, "Đơn không còn ở trạng thái cho phép thực hiện thao tác này.");

    internal const string MayDecide = """
        (r.created_by<>@person AND CASE s.approver_role
            WHEN 'DepartmentHead' THEN @role='DepartmentHead' AND r.department_id=@department
            WHEN 'Dean' THEN r.faculty_id=@faculty AND (@role='Dean' OR (@role='ViceDean' AND @delegated))
            ELSE false
        END)
        """;

    internal static RequestActions Actions(RequestFacts facts, RequestScope scope) =>
        new(Edit(facts, scope) is null, Submit(facts, scope) is null, Withdraw(facts, scope) is null, Decision(facts, scope) is null);

    internal static Refusal? Edit(RequestFacts facts, RequestScope scope) =>
        IsWriter(facts, scope) || (scope.Role == "Secretary" && facts.Faculty == scope.Faculty) ? Open(facts) : Refusal.NotAllowed;

    internal static Refusal? Submit(RequestFacts facts, RequestScope scope) =>
        !IsWriter(facts, scope) ? Refusal.NotAllowed : facts.Status == "DRAFT" ? null : Closed;

    internal static Refusal? Withdraw(RequestFacts facts, RequestScope scope) =>
        IsWriter(facts, scope) ? Open(facts) : Refusal.NotAllowed;

    internal static Refusal? Decision(RequestFacts facts, RequestScope scope) =>
        facts.Author == scope.Person ? AuthorDecision :
        !scope.CanReview ? Refusal.NotAllowed :
        facts.Current is null ? Closed :
        facts.Current.MayDecide ? null : Refusal.NotAllowed;

    /// <summary>An author who works as Dean, Vice Dean or Admin IT at the moment only reads.</summary>
    private static bool IsWriter(RequestFacts facts, RequestScope scope) => facts.Author == scope.Person && scope.CanCreate;

    private static Refusal? Open(RequestFacts facts) =>
        facts.Status == "DRAFT" || (facts.Status == "PENDING" && !facts.HasDecision) ? null : Closed;
}
