using Fms.EOffice.Data;
using Fms.EOffice.Models;
using Fms.Files.Interfaces;
using Fms.Shared.Http;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using static Fms.EOffice.Endpoints.EOfficeEndpoints;
using static Fms.Shared.Http.ApiResponses;

namespace Fms.EOffice.Endpoints;

internal static class RequestReadEndpoints
{
    internal static void MapRequestReads(this RouteGroupBuilder api)
    {
        api.MapGet("", ([AsParameters] RequestQuery query, HttpContext http, RequestList requests, CancellationToken ct) =>
            ReadAsync(http, async scope => RequestFilter.Read(query) is { } filter
                ? Results.Ok(await requests.FindAsync(filter, scope, ct))
                : Error(400, "Bộ lọc hoặc số trang không hợp lệ.")));

        api.MapGet("/{id:guid}", (Guid id, HttpContext http, RequestReader requests, CancellationToken ct) =>
            ReadAsync(http, async scope => await requests.FindAsync(id, scope, ct) is { } record
                ? Results.Ok(record) : Answer(RequestRules.Missing)));

        api.MapGet("/{id:guid}/file", (Guid id, HttpContext http, RequestReader requests, CancellationToken ct) =>
            ReadAsync(http, async scope => await requests.OpenFileAsync(id, scope, ct) is { } file
                ? await PdfUpload.SendAsync(http, file, RequestChanges.Table, id) : Answer(RequestRules.Missing)));

        api.MapGet("/departments", (HttpContext http, RequestReader requests, CancellationToken ct) =>
            ReadAsync(http, async scope => await requests.DepartmentsAsync(scope, ct) is { } items ? Results.Ok(items) : Forbidden()));

        api.MapGet("/students", (string? search, HttpContext http, RequestReader requests, CancellationToken ct) =>
            ReadAsync(http, async scope => scope.Role == "Secretary" && scope.Faculty is { } faculty
                ? QueryValues.TryReadSearch(search, out var term)
                    ? Results.Ok(await requests.StudentsAsync(faculty, term, ct)) : Error(400, "Từ khóa tìm kiếm không hợp lệ.")
                : Forbidden()));

        api.MapGet("/absence", (string? startsOn, string? endsOn, string? requestId, HttpContext http, RequestReader requests, CancellationToken ct) =>
            ReadAsync(http, async scope =>
            {
                if (!QueryValues.TryReadDay(startsOn, out var start) || start is null || !QueryValues.TryReadDay(endsOn, out var end) || end is null ||
                    end < start || !QueryValues.TryReadId(requestId, out var request))
                    return Error(400, "Hãy nhập ngày bắt đầu và ngày kết thúc hợp lệ.");
                var (absence, refusal) = await requests.AbsenceAsync(new(start.Value, end.Value), request, scope, ct);
                return refusal is null ? Results.Ok(absence) : Answer(refusal);
            }));

        api.MapGet("/class-options", (string? semesterId, string? requestId, HttpContext http, RequestReader requests, CancellationToken ct) =>
            ReadAsync(http, async scope =>
            {
                if (!Guid.TryParse(semesterId, out var semester) || !QueryValues.TryReadId(requestId, out var request))
                    return Error(400, "Hãy chọn một học kỳ và đơn hợp lệ.");
                var (options, refusal) = await requests.ClassOptionsAsync(semester, request, scope, ct);
                return refusal is null ? Results.Ok(options) : Answer(refusal);
            }));
    }
}
