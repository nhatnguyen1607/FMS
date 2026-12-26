using Fms.Shared.Http;

namespace Fms.Theses.Models;

/// <summary>What the rules need to know about a thesis. The council facts are null when there is no council.</summary>
internal sealed record ThesisFacts(Guid Id, string Status, int CompletedSteps, Guid DepartmentId, Guid SupervisorId, Guid? ReviewerId,
    Guid? CouncilId, string? CouncilStatus, Guid? CouncilSecretaryId, bool HasScores, bool IsGraded);

/// <summary>
/// Who may do what with a thesis and when. The screens ask the same rules which buttons to show, so both always agree.
/// The thesis is already known to be in the scope.
/// </summary>
internal static class ThesisRules
{
    internal const decimal HighestPlagiarismRate = 20;

    internal const string SupervisorIsSecretary = "Thư ký hội đồng nhập điểm nên không được là giảng viên hướng dẫn của khóa luận trong hội đồng.";

    private static readonly Refusal Closed = new(409, "Khóa luận đã kết thúc nên không sửa được nữa.");
    private static readonly Refusal Scored = new(409, "Khóa luận đã có điểm bảo vệ nên không thay đổi được phần này.");

    internal static Refusal? CheckEdit(ThesisScope scope, ThesisFacts thesis) =>
        !scope.ManagesTopicsOf(thesis.DepartmentId) ? Refusal.NotAllowed : CheckUnscored(thesis);

    internal static Refusal? CheckReviewer(ThesisScope scope, ThesisFacts thesis) =>
        !scope.Leads(thesis.DepartmentId) ? Refusal.NotAllowed : CheckUnscored(thesis);

    internal static Refusal? CheckOutline(ThesisScope scope, ThesisFacts thesis) =>
        !Supervises(scope, thesis) ? Refusal.NotAllowed
        : CheckOpen(thesis) ?? (thesis.CompletedSteps >= Step.Outline ? new Refusal(409, "Đề cương đã được duyệt.") : null);

    internal static Refusal? CheckDraft(ThesisScope scope, ThesisFacts thesis) =>
        !Supervises(scope, thesis) ? Refusal.NotAllowed
        : CheckOpen(thesis) ?? thesis.CompletedSteps switch
        {
            < Step.Outline => new(409, "Cần duyệt đề cương trước khi nộp bản thảo."),
            >= Step.Plagiarism => new(409, "Bản thảo đã qua kiểm tra đạo văn nên không thay được nữa."),
            _ => null,
        };

    internal static Refusal? CheckPlagiarism(ThesisScope scope, ThesisFacts thesis) =>
        !scope.IsSecretary ? Refusal.NotAllowed
        : CheckUnscored(thesis)
            ?? (thesis.CompletedSteps < Step.Draft ? new Refusal(409, "Cần có bản thảo trước khi nhập tỷ lệ trùng lặp.") : null)
            ?? (thesis.CouncilId is not null
                ? new Refusal(409, "Khóa luận đã được xếp vào hội đồng. Trưởng Bộ môn cần đưa khóa luận ra khỏi hội đồng trước khi sửa tỷ lệ.")
                : null);

    /// <summary>Scores can still be corrected after the final score was worked out.</summary>
    internal static Refusal? CheckScores(ThesisScope scope, ThesisFacts thesis) =>
        !scope.CanTeach || thesis.CouncilSecretaryId != scope.UserId ? Refusal.NotAllowed
        : (thesis.IsGraded ? null : CheckOpen(thesis))
            ?? (thesis.SupervisorId == scope.UserId ? new Refusal(409, SupervisorIsSecretary) : null)
            ?? (thesis.CouncilStatus != CouncilStatus.Approved ? new Refusal(409, "Chỉ nhập điểm sau khi Trưởng khoa duyệt hội đồng.") : null)
            ?? (thesis.CompletedSteps < Step.Plagiarism ? new Refusal(409, "Khóa luận chưa đạt điều kiện bảo vệ.") : null)
            ?? (thesis.ReviewerId is null ? new Refusal(409, "Khóa luận chưa có giảng viên phản biện.") : null);

    internal static Refusal? CheckFail(ThesisScope scope, ThesisFacts thesis) =>
        !scope.IsSecretary ? Refusal.NotAllowed : CheckOpen(thesis);

    /// <summary>A registration made by mistake is taken back. Once there is a draft the thesis has work in it and stays.</summary>
    internal static Refusal? CheckCancel(ThesisScope scope, ThesisFacts thesis) =>
        !scope.ManagesTopicsOf(thesis.DepartmentId) ? Refusal.NotAllowed
        : CheckOpen(thesis) ?? (thesis.CompletedSteps >= Step.Draft
            ? new Refusal(409, "Khóa luận đã có bản thảo nên không hủy đăng ký được nữa.") : null);

    /// <summary>Only for a fail that was recorded by hand. A fail that comes from scores changes with the scores.</summary>
    internal static Refusal? CheckUndoFail(ThesisScope scope, ThesisFacts thesis) =>
        !scope.CanReview ? Refusal.NotAllowed
        : thesis.Status != ThesisStatus.Failed || thesis.IsGraded
            ? new Refusal(409, "Chỉ hoàn tác được kết quả không đạt do Giáo vụ Khoa ghi nhận.") : null;

    private static bool Supervises(ThesisScope scope, ThesisFacts thesis) => scope.CanTeach && thesis.SupervisorId == scope.UserId;

    private static Refusal? CheckUnscored(ThesisFacts thesis) => CheckOpen(thesis) ?? (thesis.HasScores ? Scored : null);

    private static Refusal? CheckOpen(ThesisFacts thesis) => thesis.Status == ThesisStatus.InProgress ? null : Closed;
}

/// <summary>What the person may do with a thesis now.</summary>
internal sealed record ThesisActions(bool Edit, bool ChooseReviewer, bool ApproveOutline, bool SubmitDraft, bool CheckPlagiarism,
    bool EnterScores, bool RecordFail, bool Cancel, bool UndoFail)
{
    internal static ThesisActions For(ThesisScope scope, ThesisFacts thesis) => new(
        ThesisRules.CheckEdit(scope, thesis) is null, ThesisRules.CheckReviewer(scope, thesis) is null,
        ThesisRules.CheckOutline(scope, thesis) is null, ThesisRules.CheckDraft(scope, thesis) is null,
        ThesisRules.CheckPlagiarism(scope, thesis) is null, ThesisRules.CheckScores(scope, thesis) is null,
        ThesisRules.CheckFail(scope, thesis) is null, ThesisRules.CheckCancel(scope, thesis) is null,
        ThesisRules.CheckUndoFail(scope, thesis) is null);
}
