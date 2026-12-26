using Fms.Research.Data;
using Fms.Research.Models;
using Fms.Shared.Http;
using Microsoft.AspNetCore.Http;
using static Fms.Shared.Http.ApiResponses;

namespace Fms.Research.Endpoints;

internal static class OutputExport
{
    private static readonly string[] Headers =
    [
        "Năm học", "Loại công trình", "Tên công trình", "DOI hoặc mã số", "ISSN/ISBN", "Người kê khai",
        "Tác giả trong Khoa", "Tổng số tác giả", "Ngày kê khai", "Trạng thái",
    ];

    internal static async Task<IResult> ReadAsync(OutputQuery query, HttpContext http, OutputReader reader, ResearchScope scope,
        CancellationToken ct)
    {
        if (OutputFilter.Read(query with { Mine = null, Page = null, PageSize = null }) is not { } filter)
            return Error(400, "Bộ lọc hoặc số trang không hợp lệ.");

        var page = await reader.FindAsync(filter with { PageSize = ExcelExport.MaxRows + 1 }, scope, ct);
        return await ExcelExport.DownloadAsync(http, "nghien-cuu.xlsx", "Nghiên cứu", Headers, page.Items.Select(Cells));
    }

    private static object?[] Cells(OutputSummary output)
    {
        var content = output.Content;
        return
        [
            $"{content.AcademicYear}–{content.AcademicYear + 1}", CategoryName(content.Category), content.Title, content.DoiOrCode,
            content.IssnIsbn, output.DeclaredBy.Name, string.Join(", ", output.Authors), content.TotalAuthors,
            ExcelExport.LocalDate(output.DeclaredAt),
            output.Status switch
            {
                OutputStatus.Pending => "Chờ kiểm tra",
                OutputStatus.Verified => "Đã xác nhận",
                OutputStatus.Approved => "Đã duyệt",
                OutputStatus.Rejected => "Cần bổ sung",
                _ => output.Status,
            },
        ];
    }

    private static string CategoryName(string category) => category switch
    {
        "ISI_Q12" => "Bài báo ISI Q1, Q2",
        "ISI_Q34" => "Bài báo ISI Q3, Q4",
        "SCOPUS" => "Bài báo Scopus",
        "DOMESTIC" => "Bài báo trong nước",
        "PROJECT" => "Đề tài",
        "BOOK" => "Giáo trình",
        _ => category,
    };
}
