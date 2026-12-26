using System.Globalization;
using Fms.Shared.Http;
using Fms.Theses.Data;
using Fms.Theses.Models;
using Microsoft.AspNetCore.Http;
using static Fms.Shared.Http.ApiResponses;

namespace Fms.Theses.Endpoints;

internal static class ThesisExport
{
    private static readonly string[] Headers =
    [
        "Học kỳ", "Mã sinh viên", "Sinh viên", "Tên đề tài", "Khoa", "Bộ môn", "Giảng viên hướng dẫn",
        "Mốc hiện tại", "Hạn", "Trễ hạn", "Tỷ lệ trùng lặp (%)", "Điểm tổng kết", "Kết quả",
    ];

    internal static async Task<IResult> ReadAsync(ThesisQuery query, HttpContext http, ThesisReader reader, ThesisScope scope,
        CancellationToken ct)
    {
        if (ThesisFilter.Read(query with { Page = null, PageSize = null }) is not { } filter)
            return Error(400, "Bộ lọc hoặc số trang không hợp lệ.");

        var page = await reader.FindAsync(filter with { PageSize = ExcelExport.MaxRows + 1 }, scope, ct);
        return ExcelExport.Download(http, "khoa-luan.xlsx", "Khóa luận", Headers, page.Items.Select(Cells));
    }

    private static object?[] Cells(ThesisSummary thesis) =>
    [
        SemesterName(thesis.SemesterCode), thesis.StudentCode, thesis.StudentName, thesis.TitleVi, thesis.FacultyName,
        thesis.DepartmentName, thesis.Supervisor.Name, Milestone(thesis), thesis.Status == ThesisStatus.InProgress ? thesis.DueOn : null,
        thesis.Late ? "Trễ hạn" : null, thesis.PlagiarismRate, thesis.FinalScore,
        ResultName(thesis.Status),
    ];

    private static string SemesterName(string code) => int.TryParse(code.AsSpan(0, Math.Min(code.Length, 4)),
        CultureInfo.InvariantCulture, out var year) && code.Length > 4
            ? $"Học kỳ {code[4..]}, {year}–{year + 1}" : code;

    private static string Milestone(ThesisSummary thesis)
    {
        if (thesis.Step > Step.Defence)
            return ResultName(thesis.Status) is { } result ? $"{result} sau bảo vệ" : "Đã có điểm bảo vệ";

        var milestone = thesis.Step switch
        {
            Step.Outline => "Đề cương",
            Step.Draft => "Bản thảo",
            Step.Plagiarism => "Kiểm tra đạo văn",
            _ => "Bảo vệ",
        };
        return thesis.Status == ThesisStatus.Failed ? $"Dừng ở mốc {milestone}" : milestone;
    }

    private static string? ResultName(string status) => status switch
    {
        ThesisStatus.Passed => "Đạt",
        ThesisStatus.Failed => "Không đạt",
        _ => null,
    };
}
