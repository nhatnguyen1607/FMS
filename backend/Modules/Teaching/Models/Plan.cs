namespace Fms.Teaching.Models;

internal sealed record PlanHeader(Guid Id, string Status, Guid DepartmentId, string DepartmentName, Guid FacultyId, string FacultyName,
    Guid SemesterId, string SemesterCode, short AcademicYear, string? SubmitterName, DateTime? SubmittedAt, string? ReviewerName, DateTime? ReviewedAt, string? ReviewNote);

/// <summary>Total hours are null while the hours of an assigned section are not known.</summary>
internal sealed record PlanTotals(int Sections, int Unassigned, int Lecturers, int Students, decimal? Hours, int Warnings);

internal sealed record PlanSummary(PlanHeader Plan, PlanTotals Totals);

internal sealed record PlanPage(List<PlanSummary> Items, int Total, int Page, int PageSize);

internal sealed record PlanActions(bool EditSections, bool Assign, bool Submit, bool Review, bool Reopen)
{
    internal static PlanActions For(PlanScope scope, string status)
    {
        var editable = PlanStatus.CanBeEdited(status);
        return new(scope.CanEnterSections && editable, scope.CanAssign && editable, scope.CanAssign && editable,
            scope.CanReview && status == PlanStatus.Proposed, scope.CanReview && status == PlanStatus.Approved);
    }
}

internal sealed record PlanDetail(PlanHeader Plan, PlanTotals Totals, PlanActions Can, IReadOnlyList<Section> Sections);

/// <summary>Why a change was not made. Nothing was saved.</summary>
internal sealed record Refusal(int Status, string Message)
{
    internal static readonly Refusal MissingPlan = new(404, "Không tìm thấy bản phân công.");
    internal static readonly Refusal MissingSection = new(404, "Không tìm thấy lớp học phần.");
    internal static readonly Refusal Locked =
        new(409, "Bản phân công đã gửi hoặc đã duyệt nên không sửa được. Hãy tải lại trang để xem trạng thái mới.");
}
