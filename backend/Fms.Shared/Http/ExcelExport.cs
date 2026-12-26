using Fms.Shared.Infrastructure;
using Fms.Shared.Interfaces;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace Fms.Shared.Http;

public static class ExcelExport
{
    public const int MaxRows = 5000;
    public const string Missing = "Chưa cấu hình";

    public static DateOnly? LocalDate(DateTimeOffset? value) => value is { } date
        ? DateOnly.FromDateTime(date.ToOffset(TimeSpan.FromHours(7)).DateTime) : null;

    /// <summary>Data that leaves FMS is recorded in the history of the person who took it.</summary>
    public static async Task<IResult> DownloadAsync(HttpContext http, string file, string sheet, string[] headers,
        IEnumerable<object?[]> rows)
    {
        http.Response.Headers.CacheControl = "no-store";
        var limited = rows.Take(MaxRows + 1).ToArray();
        if (limited.Length > MaxRows) return ApiResponses.Error(409, "Có hơn 5.000 dòng. Hãy lọc bớt rồi xuất lại.");
        var workbook = ExcelWorkbook.Write(sheet, headers, limited);
        await RecordAsync(http, new { report = sheet, fileName = file, rows = limited.Length });
        return Results.File(workbook, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", file);
    }

    private static async Task RecordAsync(HttpContext http, object export)
    {
        var ct = http.RequestAborted;
        var actor = ApiResponses.GetActor(http);
        await using var connection = await http.RequestServices.GetRequiredService<NpgsqlDataSource>().OpenConnectionAsync(ct);
        await using var transaction = await connection.BeginTransactionAsync(ct);
        await http.RequestServices.GetRequiredService<IAuditLog>().RecordAsync(connection, transaction,
            new(actor, "report.exported", "users", actor.UserId!.Value, null, export), ct);
        await transaction.CommitAsync(ct);
    }
}
