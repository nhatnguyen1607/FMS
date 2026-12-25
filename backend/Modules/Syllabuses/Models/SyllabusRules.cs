using Fms.Shared.Http;

namespace Fms.Syllabuses.Models;

/// <summary>Status names the step that is due, so a faculty without a vice dean for training never waits for one.</summary>
internal sealed record SyllabusFacts(Guid Id, Guid CourseId, string Status, Guid WrittenBy, Guid DepartmentId, Guid FacultyId,
    bool HasViceDean, int Outcomes, int OutdatedLinks);

/// <summary>Who may do what with a version and when. The scope has already limited the courses. The screens get their buttons from the same rules.</summary>
internal static class SyllabusRules
{
    internal static readonly Refusal Missing = new(404, "Không tìm thấy đề cương trong phạm vi của bạn.");
    internal static readonly Refusal AlreadyOpen = new(409, "Học phần đang có một bản chưa duyệt xong. Hãy sửa bản đó, mỗi học phần chỉ có một bản đang soạn.");

    internal static Refusal? CheckEdit(SyllabusScope scope, SyllabusFacts syllabus) =>
        !scope.CanWrite ? Refusal.NotAllowed
        : syllabus.Status is SyllabusStatus.Draft or SyllabusStatus.Returned ? null
        : syllabus.Status == SyllabusStatus.Approved ? new(409, "Bản đã duyệt không sửa được. Hãy tạo phiên bản mới.")
        : new(409, "Đề cương đang chờ duyệt nên không sửa được. Cần được trả lại trước khi sửa.");

    internal static Refusal? CheckSubmit(SyllabusScope scope, SyllabusFacts syllabus) =>
        CheckEdit(scope, syllabus)
        ?? (syllabus.Outcomes == 0 ? new(409, "Hãy nhập ít nhất một CLO trước khi gửi duyệt.")
        : syllabus.OutdatedLinks > 0 ? new(409, "Ma trận còn PLO đã đổi hoặc không còn áp dụng. Hãy sửa ma trận trước khi gửi duyệt.")
        : null);

    /// <summary>Everybody decides at their own step, also about a syllabus they wrote, so no step is left out.</summary>
    internal static Refusal? CheckReturn(SyllabusScope scope, SyllabusFacts syllabus) =>
        !scope.CanReview ? Refusal.NotAllowed
        : ReviewerOf(syllabus.Status) is not { } reviewer ? new(409, "Đề cương không ở bước chờ duyệt.")
        : reviewer.Role != scope.Role ? new(409, $"Đề cương đang chờ {reviewer.Name} duyệt.")
        : null;

    internal static Refusal? CheckApprove(SyllabusScope scope, SyllabusFacts syllabus) =>
        CheckReturn(scope, syllabus)
        ?? (syllabus.OutdatedLinks > 0
            ? new(409, "PLO trong ma trận đã đổi sau khi gửi duyệt. Hãy trả lại để sửa ma trận.")
            : null);

    /// <summary>The order of document 04: department head, vice dean for training, Dean.</summary>
    internal static string NextStatus(SyllabusFacts syllabus) => syllabus.Status switch
    {
        SyllabusStatus.HeadReview when syllabus.HasViceDean => SyllabusStatus.ViceDeanReview,
        SyllabusStatus.HeadReview or SyllabusStatus.ViceDeanReview => SyllabusStatus.DeanReview,
        SyllabusStatus.DeanReview => SyllabusStatus.Approved,
        _ => throw new InvalidOperationException($"A syllabus with status {syllabus.Status} has no next step."),
    };

    private static (string Role, string Name)? ReviewerOf(string status) => status switch
    {
        SyllabusStatus.HeadReview => ("DepartmentHead", "Trưởng Bộ môn"),
        SyllabusStatus.ViceDeanReview => ("ViceDean", "Phó Trưởng khoa Đào tạo"),
        SyllabusStatus.DeanReview => ("Dean", "Trưởng khoa"),
        _ => null,
    };
}

internal sealed record SyllabusActions(bool Edit, bool Submit, bool Approve, bool Return)
{
    internal static SyllabusActions For(SyllabusScope scope, SyllabusFacts syllabus) => new(
        SyllabusRules.CheckEdit(scope, syllabus) is null, SyllabusRules.CheckSubmit(scope, syllabus) is null,
        SyllabusRules.CheckApprove(scope, syllabus) is null, SyllabusRules.CheckReturn(scope, syllabus) is null);
}
