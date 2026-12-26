using Fms.Lecturers.Data;
using Fms.Lecturers.Models;
using Fms.Shared.Http;
using Fms.Shared.Interfaces;
using Microsoft.AspNetCore.Http;
using static Fms.Shared.Http.ApiResponses;

namespace Fms.Lecturers.Endpoints;

internal static class WorkloadExport
{
    private static readonly string[] Headers =
    [
        "Mã cán bộ", "Họ và tên", "Bộ môn", "Định mức giảng dạy", "Giảm trừ", "Giờ giảng dạy",
        "Giờ khóa luận", "Giờ còn thiếu", "Giờ vượt", "Định mức nghiên cứu", "Giờ nghiên cứu", "Tình trạng",
    ];

    internal static async Task<IResult> ReadAsync([AsParameters] WorkloadQuery query, HttpContext http, WorkloadReader reader,
        CancellationToken ct)
    {
        if (WorkloadScope.For(http.Features.Get<ICurrentUser>()!.Active) is not { CanExport: true } scope) return Forbidden();
        if (WorkloadFilter.Read(query with { Page = null, PageSize = null }) is not { } filter)
            return Error(400, "Bộ lọc hoặc số trang không hợp lệ.");

        var page = await reader.FindAsync(filter with { PageSize = ExcelExport.MaxRows + 1 }, scope, ct);
        return await ExcelExport.DownloadAsync(http, $"gio-ca-nam-{filter.AcademicYear}.xlsx", "Giờ cả năm", Headers, page.Items.Select(Cells));
    }

    private static object?[] Cells(WorkloadRow row)
    {
        var numbers = row.Numbers!;
        return
        [
            row.Person.StaffCode, row.Person.Name, row.Person.Department, Hours(numbers.TeachingQuota),
            Hours(numbers.ReductionHours), Hours(numbers.TeachingHours), Hours(numbers.ThesisHours),
            Hours(row.MissingHours), Hours(numbers.OvertimeHours), Hours(numbers.ResearchQuota), Hours(numbers.ResearchHours),
            row.State switch
            {
                WorkloadState.Incomplete => "Chưa đủ số liệu",
                WorkloadState.Below => "Còn thiếu giờ",
                WorkloadState.Met => "Đủ giờ",
                _ => row.State,
            },
        ];
    }

    private static object Hours(decimal? value) => (object?)value ?? ExcelExport.Missing;
}
