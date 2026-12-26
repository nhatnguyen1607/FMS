using Fms.Shared.Http;

namespace Fms.EOffice.Models;

/// <summary>Who may ever make a change, and when it is possible. The two are apart so that nobody without the right learns more.</summary>
internal sealed record RequestRule(Func<RequestFacts, RequestScope, Refusal?> Permission, Func<RequestFacts, RequestScope, Refusal?> State)
{
    internal Refusal? Check(RequestFacts facts, RequestScope scope) => Permission(facts, scope) ?? State(facts, scope);
}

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
        new(Edit.Check(facts, scope) is null, Submit.Check(facts, scope) is null, Withdraw.Check(facts, scope) is null,
            Decision.Check(facts, scope) is null);

    internal static readonly RequestRule Edit = new(
        (facts, scope) => IsWriter(facts, scope) || (scope.Role == "Secretary" && facts.Faculty == scope.Faculty) ? null : Refusal.NotAllowed,
        CheckOpen);

    internal static readonly RequestRule Submit = new(CheckWriter, (facts, _) => facts.Status == RequestStatus.Draft ? null : Closed);

    internal static readonly RequestRule Withdraw = new(CheckWriter, CheckOpen);

    internal static readonly RequestRule Decision = new(
        (facts, scope) => facts.Author == scope.Person ? AuthorDecision : scope.CanReview ? null : Refusal.NotAllowed,
        (facts, _) => facts.Current is null ? Closed : facts.Current.MayDecide ? null : Refusal.NotAllowed);

    /// <summary>An author who works as Dean, Vice Dean or Admin IT at the moment only reads.</summary>
    private static bool IsWriter(RequestFacts facts, RequestScope scope) => facts.Author == scope.Person && scope.CanCreate;

    private static Refusal? CheckWriter(RequestFacts facts, RequestScope scope) => IsWriter(facts, scope) ? null : Refusal.NotAllowed;

    private static Refusal? CheckOpen(RequestFacts facts, RequestScope scope) =>
        facts.Status == RequestStatus.Draft || (facts.Status == RequestStatus.Pending && !facts.HasDecision) ? null : Closed;
}
