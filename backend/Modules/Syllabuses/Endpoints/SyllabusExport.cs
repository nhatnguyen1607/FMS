using Fms.Shared.Http;
using Fms.Syllabuses.Data;
using Fms.Syllabuses.Models;
using Microsoft.AspNetCore.Http;
using static Fms.Shared.Http.ApiResponses;

namespace Fms.Syllabuses.Endpoints;

internal static class SyllabusExport
{
    private static readonly string[] Headers =
    [
        "Mã học phần", "Học phần", "Bộ môn", "Trạng thái", "Phiên bản đã duyệt", "Ngày duyệt", "Cần cập nhật",
    ];

    internal static async Task<IResult> ReadAsync(CourseQuery query, HttpContext http, SyllabusReader reader, SyllabusScope scope,
        CancellationToken ct)
    {
        if (CourseFilter.Read(query with { Page = null, PageSize = null }) is not { } filter)
            return Error(400, "Bộ lọc hoặc số trang không hợp lệ.");

        var page = await reader.FindAsync(filter with { PageSize = ExcelExport.MaxRows + 1 }, scope, ct);
        return await ExcelExport.DownloadAsync(http, "de-cuong.xlsx", "Đề cương", Headers, page.Items.Select(Cells));
    }

    private static object?[] Cells(CourseSummary course) =>
    [
        course.Code, course.Name, course.DepartmentName, StatusName(course.Status), course.ApprovedVersion,
        ExcelExport.LocalDate(course.ApprovedAt), course.IsOutdated ? "PLO đã đổi" : null,
    ];

    private static string StatusName(string status) => status switch
    {
        SyllabusStatus.None => "Chưa có",
        SyllabusStatus.Draft => "Đang soạn",
        SyllabusStatus.HeadReview => $"Chờ {RoleLabels.DisplayName("DepartmentHead")}",
        SyllabusStatus.ViceDeanReview => $"Chờ {RoleLabels.DisplayName("ViceDean")} Đào tạo",
        SyllabusStatus.DeanReview => $"Chờ {RoleLabels.DisplayName("Dean")}",
        SyllabusStatus.Approved => "Đã duyệt",
        SyllabusStatus.Returned => "Bị trả lại",
        _ => status,
    };
}
