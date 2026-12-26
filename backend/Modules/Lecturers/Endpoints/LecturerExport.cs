using Fms.Lecturers.Data;
using Fms.Lecturers.Models;
using Fms.Shared.Http;
using Fms.Shared.Interfaces;
using Microsoft.AspNetCore.Http;
using static Fms.Shared.Http.ApiResponses;

namespace Fms.Lecturers.Endpoints;

internal static class LecturerExport
{
    private static readonly string[] Headers = ["Mã cán bộ", "Họ và tên", "Email", "Khoa", "Bộ môn", "Học hàm", "Học vị", "Vai trò"];

    internal static async Task<IResult> ReadAsync([AsParameters] LecturerQuery query, HttpContext http, LecturerDirectory directory,
        CancellationToken ct)
    {
        if (LecturerScope.For(http.Features.Get<ICurrentUser>()!.Active) is not { CanExport: true } scope) return Forbidden();
        if (LecturerFilter.Read(query with { Page = null, PageSize = null }) is not { } filter)
            return Error(400, "Bộ lọc hoặc số trang không hợp lệ.");

        var page = await directory.FindAsync(filter with { PageSize = ExcelExport.MaxRows + 1 }, scope, ct);
        return await ExcelExport.DownloadAsync(http, "giang-vien.xlsx", "Giảng viên", Headers, page.Items.Select(Cells));
    }

    private static object?[] Cells(Lecturer lecturer) =>
    [
        lecturer.StaffCode, lecturer.Name, lecturer.Email, string.Join(", ", lecturer.Faculties), string.Join(", ", lecturer.Departments),
        lecturer.AcademicRank switch { "GS" => "Giáo sư", "PGS" => "Phó Giáo sư", _ => lecturer.AcademicRank },
        lecturer.Degree switch { "TSKH" => "Tiến sĩ khoa học", "TS" => "Tiến sĩ", "THS" => "Thạc sĩ", "CN" => "Cử nhân", _ => lecturer.Degree },
        string.Join(", ", lecturer.Roles.Select(RoleLabels.DisplayName)),
    ];
}
