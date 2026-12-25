namespace Fms.Theses.Models;

/// <summary>Why a change was not made, with the HTTP status that fits.</summary>
internal sealed record Refusal(int Status, string Message)
{
    internal static readonly Refusal MissingThesis = new(404, "Không tìm thấy khóa luận trong phạm vi của bạn.");
    internal static readonly Refusal MissingCouncil = new(404, "Không tìm thấy hội đồng trong phạm vi của bạn.");
    internal static readonly Refusal NotAllowed = new(403, "Bạn không có quyền thực hiện thao tác này.");
    internal static readonly Refusal Outdated = new(409, "Dữ liệu vừa được người khác thay đổi. Hãy tải lại trang rồi thử lại.");
}
