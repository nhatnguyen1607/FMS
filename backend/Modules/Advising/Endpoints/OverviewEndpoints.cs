using Fms.Advising.Data;
using Fms.Advising.Models;
using Fms.Shared.Http;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using static Fms.Advising.Endpoints.AdvisingEndpoints;
using static Fms.Shared.Http.ApiResponses;

namespace Fms.Advising.Endpoints;

internal static class OverviewEndpoints
{
    internal static void MapOverview(this RouteGroupBuilder api)
    {
        api.MapGet("/classes", (HttpContext http, ClassReader store, CancellationToken ct) =>
            ReadAsync(http, AdvisingRules.Allowed, async scope =>
            {
                if (ClassFilter.Read(http.Request.Query) is not { } filter) return BadFilter();
                return Detail(await store.ListAsync(scope, filter, ct));
            }));
        api.MapGet("/classes/options", (HttpContext http, ClassReader store, CancellationToken ct) =>
            ReadAsync(http, AdvisingRules.Allowed, async scope => Results.Ok(await store.OptionsAsync(scope, ct))));
        api.MapGet("/classes/{id:guid}", (HttpContext http, Guid id, ClassReader store, CancellationToken ct) =>
            ReadAsync(http, AdvisingRules.Allowed, async scope => TrySemester(http, out var semester)
                ? Detail(await store.DetailAsync(scope, id, semester, ct)) : BadFilter()));
        api.MapGet("/classes/{id:guid}/students", (HttpContext http, Guid id, ClassReader store, CancellationToken ct) =>
            ReadAsync(http, AdvisingRules.Writer, async scope => !QueryValues.TryReadSearch(http.Request.Query["search"], out var search)
                ? BadFilter() : await store.StudentsAsync(scope, id, search, ct) is { } students ? Results.Ok(students) : Forbidden()));
        api.MapGet("/students", (HttpContext http, StudentReader store, CancellationToken ct) =>
            ReadAsync(http, AdvisingRules.Results, async scope => StudentFilter.Read(http.Request.Query) is { } filter
                ? Detail(await store.ListAsync(scope, filter, ct)) : BadFilter()));
        api.MapGet("/students/{id:guid}", (HttpContext http, Guid id, StudentReader store, CancellationToken ct) =>
            ReadAsync(http, AdvisingRules.Results, async scope => Detail(await store.DetailAsync(scope, id, ct))));
        api.MapGet("/scholarships", (HttpContext http, ScholarshipReader store, CancellationToken ct) =>
            ReadAsync(http, AdvisingRules.Results, async scope => ScholarshipFilter.Read(http.Request.Query) is { } filter
                ? Detail(await store.ListAsync(scope, filter, ct)) : BadFilter()));
        api.MapGet("/grades", (HttpContext http, GradeReader store, CancellationToken ct) =>
            ReadAsync(http, AdvisingRules.Grades, async scope => GradeFilter.Read(http.Request.Query) is { } filter
                ? Detail(await store.ListAsync(scope, filter, ct)) : BadFilter()));
        api.MapGet("/grades/alerts", (HttpContext http, GradeReader store, CancellationToken ct) =>
            ReadAsync(http, AdvisingRules.Grades, async scope =>
            {
                string? size = http.Request.Query["pageSize"];
                if (!QueryValues.TryReadPageSize(size, out var limit)) return BadFilter();
                if (string.IsNullOrEmpty(size)) limit = 2;
                return limit <= 10 ? Results.Ok(await store.AlertsAsync(scope, limit, ct)) : BadFilter();
            }));
        api.MapGet("/grades/{courseId:guid}", (HttpContext http, Guid courseId, GradeReader store, CancellationToken ct) =>
            ReadAsync(http, AdvisingRules.Grades, async scope => TrySemester(http, out var semester)
                ? Detail(await store.DetailAsync(scope, courseId, semester, ct)) : BadFilter()));
        api.MapGet("/departments", (HttpContext http, GradeReader store, CancellationToken ct) =>
            ReadAsync(http, AdvisingRules.WholeFaculty, async scope => Results.Ok(await store.DepartmentsAsync(scope, ct))));
    }

    private static bool TrySemester(HttpContext http, out Guid? id) => QueryValues.TryReadId(http.Request.Query["semesterId"], out id);
}
