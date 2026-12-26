using Fms.EOffice.Data;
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
    private static readonly Refusal Over = new(409, "Thời gian trong đơn đã qua nên không hủy được nữa.");
    private static readonly Refusal Closed = new(409, "Đơn không còn ở trạng thái cho phép thực hiện thao tác này.");

    private const string DecidesForFaculty = "(r.faculty_id=@faculty AND (@role='Dean' OR (@role='ViceDean' AND @delegated)))";

    /// <summary>A department head who is away does not hold a request up: after 48 hours the faculty may decide that step in their place.</summary>
    internal const string MayDecide = $"""
        (r.created_by<>@person AND CASE s.approver_role
            WHEN 'DepartmentHead' THEN (@role='DepartmentHead' AND r.department_id=@department) OR ({RequestSql.Overdue} AND {DecidesForFaculty})
            WHEN 'Dean' THEN {DecidesForFaculty}
            ELSE false
        END)
        """;
    internal const string MaySettleCancel = $"(r.status='APPROVED' AND r.cancel_requested_at IS NOT NULL AND r.created_by<>@person AND {DecidesForFaculty})";

    internal static RequestActions Actions(RequestFacts facts, RequestScope scope) =>
        new(Edit.Check(facts, scope) is null, Submit.Check(facts, scope) is null, Withdraw.Check(facts, scope) is null,
            Decision.Check(facts, scope) is null, Copy.Check(facts, scope) is null, Cancel.Check(facts, scope) is null,
            SettleCancel(confirm: false).Check(facts, scope) is null);

    internal static readonly RequestRule Edit = new(
        (facts, scope) => IsWriter(facts, scope) || (scope.Role == "Secretary" && facts.Faculty == scope.Faculty) ? null : Refusal.NotAllowed,
        CheckOpen);

    internal static readonly RequestRule Submit = new(CheckWriter, (facts, _) => facts.Status == RequestStatus.Draft ? null : Closed);

    internal static readonly RequestRule Withdraw = new(CheckWriter, CheckOpen);

    internal static readonly RequestRule Decision = new(
        (facts, scope) => facts.Author == scope.Person ? AuthorDecision : scope.CanReview ? null : Refusal.NotAllowed,
        (facts, _) => facts.Current is null ? Closed : facts.Current.MayDecide ? null : Refusal.NotAllowed);

    /// <summary>A closed request never opens again. Its author starts a new one from what it says.</summary>
    private static readonly RequestRule Copy = new(CheckWriter,
        (facts, _) => facts.Status is RequestStatus.Draft or RequestStatus.Pending or RequestStatus.Approved ? Closed : null);

    internal static readonly RequestRule Cancel = new(CheckWriter,
        (facts, _) => facts.Status != RequestStatus.Approved || facts.CancelRequested ? Closed : facts.IsOver ? Over : null);

    internal static RequestRule SettleCancel(bool confirm) => new(
        (facts, scope) => facts.Author == scope.Person ? AuthorDecision : scope.Role is "Dean" or "ViceDean" ? null : Refusal.NotAllowed,
        (facts, _) => facts.Status != RequestStatus.Approved || !facts.CancelRequested ? Closed : confirm && facts.IsOver ? Over : null);

    /// <summary>An author who works as Dean or Admin IT at the moment only reads.</summary>
    private static bool IsWriter(RequestFacts facts, RequestScope scope) => facts.Author == scope.Person && scope.CanCreate;

    private static Refusal? CheckWriter(RequestFacts facts, RequestScope scope) => IsWriter(facts, scope) ? null : Refusal.NotAllowed;

    private static Refusal? CheckOpen(RequestFacts facts, RequestScope scope) =>
        facts.Status == RequestStatus.Draft || (facts.Status == RequestStatus.Pending && !facts.HasDecision) ? null : Closed;
}
