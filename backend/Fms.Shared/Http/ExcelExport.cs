using Fms.Shared.Infrastructure;
using Microsoft.AspNetCore.Http;

namespace Fms.Shared.Http;

public static class ExcelExport
{
    public const int MaxRows = 20_000;
    public const string Missing = "Chưa cấu hình";

    public static DateOnly? LocalDate(DateTimeOffset? value) => value is { } date
        ? DateOnly.FromDateTime(date.ToOffset(TimeSpan.FromHours(7)).DateTime) : null;

    /// <summary>Data that leaves FMS is recorded in the history of the person who took it.</summary>
    public static async Task<IResult> DownloadAsync(HttpContext http, string file, string sheet, string[] headers,
        IEnumerable<object?[]> rows)
    {
        http.Response.Headers.CacheControl = "no-store";
        var limited = rows.Take(MaxRows + 1).ToArray();
        if (limited.Length > MaxRows) return ApiResponses.Error(409, "Có hơn 20.000 dòng. Hãy lọc bớt rồi xuất lại.");
        var workbook = ExcelWorkbook.Write(sheet, headers, limited);
        var actor = ApiResponses.GetActor(http);
        await AccessHistory.RecordAsync(http, new(actor, "report.exported", "report_exports", actor.UserId!.Value, null,
            new { report = sheet, fileName = file, rows = limited.Length }));
        return Results.File(workbook, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", file);
    }
}
