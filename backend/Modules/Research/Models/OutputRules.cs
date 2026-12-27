using Fms.Shared.Http;

namespace Fms.Research.Models;

internal sealed record LinkedAuthor(Guid Id, string Role);

internal sealed record OutputFacts(Guid Id, string Status, Guid DeclaredBy, Guid? FacultyId, int TotalAuthors, IReadOnlyList<LinkedAuthor> Authors)
{
    internal bool HasAuthor(Guid person) => Authors.Any(author => author.Id == person);
}

/// <summary>Who may do what with an output and when. The screens get their buttons from the same rules.</summary>
internal static class OutputRules
{
    internal static readonly Refusal Missing = new(404, "Không tìm thấy công trình trong phạm vi của bạn.");
    private static readonly Refusal OwnOutput = new(403, "Bạn là tác giả của công trình này nên người khác phải kiểm tra và duyệt.");

    internal static Refusal? CheckEdit(ResearchScope scope, OutputFacts output) =>
        !scope.CanDeclare || output.DeclaredBy != scope.UserId ? Refusal.NotAllowed
        : output.Status is OutputStatus.Pending or OutputStatus.Rejected ? null
        : new(409, "Giáo vụ Khoa đã xác nhận công trình nên không sửa được nữa. Cần được trả lại trước khi sửa.");

    internal static Refusal? CheckDecideAuthors(ResearchScope scope, OutputFacts output) =>
        output.DeclaredBy == scope.UserId ? null : Refusal.NotAllowed;

    internal static Refusal? CheckJoin(ResearchScope scope, OutputFacts output) =>
        !scope.CanDeclare ? Refusal.NotAllowed
        : output.HasAuthor(scope.UserId) ? new(409, "Bạn đã có trong danh sách tác giả của công trình này.")
        : CheckAddingAuthor(output);

    internal static Refusal? CheckAddingAuthor(OutputFacts output) =>
        output.Status == OutputStatus.Approved
        ? new(409, "Công trình đã được duyệt. Trưởng khoa hoặc Phó Trưởng khoa cần trả lại trước khi thêm tác giả.")
        : null;

    /// <summary>The person who declared the output stays responsible for it.</summary>
    internal static Refusal? CheckLeave(ResearchScope scope, OutputFacts output) =>
        output.DeclaredBy == scope.UserId || !output.HasAuthor(scope.UserId) ? Refusal.NotAllowed
        : output.Status == OutputStatus.Approved ? new(409, "Công trình đã được duyệt nên không rút tên được nữa.")
        : null;

    internal static Refusal? CheckVerify(ResearchScope scope, OutputFacts output) =>
        CheckReviewer(scope, output, scope.CanVerify)
        ?? (output.Status == OutputStatus.Pending ? null : new(409, "Chỉ xác nhận được công trình đang chờ kiểm tra."));

    internal static Refusal? CheckApprove(ResearchScope scope, OutputFacts output) =>
        CheckReviewer(scope, output, scope.CanApprove)
        ?? (output.Status == OutputStatus.Verified ? null : new(409, "Chỉ duyệt được công trình Giáo vụ Khoa đã xác nhận."));

    /// <summary>The Secretary returns what waits for a check, the approver what the Secretary let through.</summary>
    internal static Refusal? CheckReturn(ResearchScope scope, OutputFacts output) =>
        CheckReviewer(scope, output, scope.CanVerify || scope.CanApprove)
        ?? (output.Status switch
        {
            OutputStatus.Pending when scope.CanVerify => null,
            OutputStatus.Verified or OutputStatus.Approved when scope.CanApprove => null,
            _ => new Refusal(409, "Không trả lại được công trình ở trạng thái này."),
        });

    /// <summary>The linked authors must fit in the declared number, with room for the lead author when that is somebody else.</summary>
    internal static Refusal? CheckAuthors(int totalAuthors, IReadOnlyCollection<string> roles)
    {
        var leads = roles.Count(role => role == AuthorRole.Lead);
        if (leads > 1) return new(409, "Công trình đã có tác giả chính.");
        if (totalAuthors == 1 && leads == 0) return new(400, "Công trình một tác giả thì người kê khai là tác giả chính.");
        return roles.Count + (1 - leads) > totalAuthors
            ? new(409, $"Công trình khai {totalAuthors} tác giả, không đủ chỗ cho các tác giả đã liên kết và tác giả chính.")
            : null;
    }

    private static Refusal? CheckReviewer(ResearchScope scope, OutputFacts output, bool mayReview) =>
        !mayReview || output.FacultyId is null || output.FacultyId != scope.FacultyId ? Refusal.NotAllowed
        : output.HasAuthor(scope.UserId) ? OwnOutput
        : null;
}

internal sealed record OutputActions(bool Edit, bool Leave, bool Verify, bool Approve, bool Return, bool DecideAuthors)
{
    internal static OutputActions For(ResearchScope scope, OutputFacts output) => new(
        OutputRules.CheckEdit(scope, output) is null, OutputRules.CheckLeave(scope, output) is null,
        OutputRules.CheckVerify(scope, output) is null, OutputRules.CheckApprove(scope, output) is null,
        OutputRules.CheckReturn(scope, output) is null, OutputRules.CheckDecideAuthors(scope, output) is null);
}
