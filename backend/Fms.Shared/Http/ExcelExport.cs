using Fms.Shared.Infrastructure;
using Microsoft.AspNetCore.Http;

namespace Fms.Shared.Http;

public static class ExcelExport
{
    public const int MaxRows = 5000;
    public const string Missing = "Chưa cấu hình";

    public static DateOnly? LocalDate(DateTimeOffset? value) => value is { } date
        ? DateOnly.FromDateTime(date.ToOffset(TimeSpan.FromHours(7)).DateTime) : null;

    public static IResult Download(HttpContext http, string file, string sheet, string[] headers,
        IEnumerable<object?[]> rows)
    {
        http.Response.Headers.CacheControl = "no-store";
        var limited = rows.Take(MaxRows + 1).ToArray();
        return limited.Length > MaxRows
            ? ApiResponses.Error(409, "Có hơn 5.000 dòng. Hãy lọc bớt rồi xuất lại.")
            : Results.File(ExcelWorkbook.Write(sheet, headers, limited),
                "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", file);
    }
}
