using Fms.Shared.Http;

namespace Fms.Theses.Models;

internal static class Missing
{
    internal static readonly Refusal Thesis = new(404, "Không tìm thấy khóa luận trong phạm vi của bạn.");
    internal static readonly Refusal Council = new(404, "Không tìm thấy hội đồng trong phạm vi của bạn.");
}
