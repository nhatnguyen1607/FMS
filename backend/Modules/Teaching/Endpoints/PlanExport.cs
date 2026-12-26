using Fms.Shared.Http;
using Fms.Teaching.Data;
using Fms.Teaching.Models;
using Microsoft.AspNetCore.Http;
using static Fms.Shared.Http.ApiResponses;

namespace Fms.Teaching.Endpoints;

internal static class PlanExport
{
    private static readonly string[] Headers =
    [
        "Mã lớp", "Mã học phần", "Học phần", "Số tín chỉ", "Sĩ số", "Ngôn ngữ", "Loại lớp", "Lịch học",
        RoleLabels.DisplayName("Lecturer"), "Giờ quy đổi", "Giải trình vượt giờ",
    ];

    internal static async Task<IResult> ReadAsync(Guid id, HttpContext http, TeachingReader reader, PlanScope scope, CancellationToken ct)
    {
        if (!scope.CanExport) return Forbidden();
        if (await reader.FindPlanAsync(id, scope, ct) is not { } plan)
            return TeachingRequests.Answer(Models.Refusal.MissingPlan);
        return await ExcelExport.DownloadAsync(http, $"phan-cong-{plan.Plan.SemesterCode}.xlsx", "Phân công", Headers, plan.Sections.Select(Cells));
    }

    private static object?[] Cells(Section section) =>
    [
        section.ClassCode, section.Course.Code, section.Course.Name, section.Course.Credits, section.StudentCount,
        section.Language == "EN" ? "Tiếng Anh" : "Tiếng Việt",
        section.ClassType == "CLC" ? "Lớp chất lượng cao" : "Lớp thường",
        string.Join("; ", section.Sessions.Select(SessionText)), section.Lecturer?.Name,
        section.Lecturer is null ? null : (object?)section.ConvertedHours ?? ExcelExport.Missing,
        section.Lecturer is { Overloaded: true } lecturer ? lecturer.OverloadReason : null,
    ];

    private static string SessionText(Session session)
    {
        var day = session.Weekday == 7 ? "Chủ nhật" : $"Thứ {session.Weekday + 1}";
        var periods = session.FirstPeriod == session.LastPeriod ? $"{session.FirstPeriod}" : $"{session.FirstPeriod}–{session.LastPeriod}";
        return $"{day}, tiết {periods}, phòng {session.Room}";
    }
}
