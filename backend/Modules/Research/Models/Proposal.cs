using Fms.Shared.Http;

namespace Fms.Research.Models;

internal enum ProposalAction { Edit, Endorse, Approve, Return, Report, Result, Correction, Proceedings }

internal sealed record Proposal(Guid Id, Guid Faculty, Guid Owner, Guid Editor, string State, bool Endorsed, DateOnly Today,
    DateOnly? HeldOn, DateTimeOffset Version)
{
    internal static readonly Refusal Own = new(403, "Bạn là người lập nên người khác phải duyệt.");
    private static readonly Refusal Edited = new(403, "Bạn là người sửa bản này nên người khác phải duyệt.");

    internal static string[] Decisions(ResearchScope scope) =>
        scope.CanEndorse ? ["ENDORSING"] : scope.IsDean ? ["APPROVING"] : scope.IsSecretary ? ["SUBMITTED"] : [];

    internal Refusal? Check(ProposalAction action, ResearchScope scope, VersionCheck version)
    {
        var own = Owner == scope.UserId;
        var permitted = action switch
        {
            ProposalAction.Edit => HeldOn.HasValue ? scope.IsSecretary : own && scope.CanRegister,
            ProposalAction.Report => own && scope.CanDeclare,
            ProposalAction.Result or ProposalAction.Correction or ProposalAction.Proceedings => scope.IsSecretary,
            ProposalAction.Endorse => scope.CanEndorse,
            ProposalAction.Approve => scope.IsDean,
            ProposalAction.Return => scope.IsDean || scope.CanEndorse,
            _ => false,
        };
        if (!permitted) return Refusal.NotAllowed;
        if (own && action is ProposalAction.Endorse or ProposalAction.Approve or ProposalAction.Return or ProposalAction.Result or ProposalAction.Correction)
            return Own;
        if (Editor == scope.UserId && action is ProposalAction.Endorse or ProposalAction.Approve or ProposalAction.Return)
            return Edited;
        if (version.Check(Version) is { } stale) return stale;
        if (action == ProposalAction.Edit)
            return !Endorsed && State is "RETURNED" or "ENDORSING" or "APPROVING" ? null
                : new(409, "Đã qua bước duyệt nên không sửa được nữa. Cần được trả lại trước khi sửa.");
        if (action == ProposalAction.Proceedings)
            return State == "APPROVED" && HeldOn <= Today ? null
                : new(409, "Chỉ tải kỷ yếu lên sau khi hội thảo đã được duyệt và diễn ra.");
        if (action == ProposalAction.Report) return State is "IN_PROGRESS" or "SUBMITTED" ? null : WrongStep();
        if (action == ProposalAction.Correction) return State is "PASSED" or "FAILED" ? null : new(409, "Đề tài chưa có kết quả nghiệm thu để sửa.");
        if (!Decisions(scope).Contains(State)) return WrongStep();
        return action != ProposalAction.Return && HeldOn < Today
            ? new(409, "Ngày tổ chức đã qua. Hãy trả lại để chọn ngày khác.") : null;
    }

    private Refusal WrongStep() => new(409, State switch
    {
        "ENDORSING" => $"Hồ sơ đang chờ {RoleLabels.DisplayName("ViceDean")} phụ trách nghiên cứu duyệt sơ bộ.",
        "APPROVING" => $"Hồ sơ đang chờ {RoleLabels.DisplayName("Dean")} duyệt.",
        "RETURNED" => "Hồ sơ đã bị trả lại và đang chờ chỉnh sửa.",
        "IN_PROGRESS" => "Đề tài đang chờ nộp báo cáo.",
        "SUBMITTED" => "Đề tài đang chờ nghiệm thu.",
        "APPROVED" => "Hội thảo đã được duyệt.",
        _ => "Đề tài đã nghiệm thu.",
    });

    internal object Actions(ResearchScope scope)
    {
        bool Can(ProposalAction action) => Check(action, scope, new(Version)) is null;
        var canEdit = Can(ProposalAction.Edit);
        var canEndorse = Can(ProposalAction.Endorse);
        var canApprove = Can(ProposalAction.Approve);
        var canReturn = Can(ProposalAction.Return);
        if (HeldOn.HasValue)
            return new { canEdit, canEndorse, canApprove, canReturn, canUploadProceedings = Can(ProposalAction.Proceedings) };
        return new
        {
            canEdit, canEndorse, canApprove, canReturn, canSubmitReport = Can(ProposalAction.Report),
            canRecordResult = Can(ProposalAction.Result), canCorrectResult = Can(ProposalAction.Correction),
        };
    }
}
