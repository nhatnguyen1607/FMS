using Fms.Catalog.Data;
using Fms.Catalog.Models;
using Fms.Shared.Interfaces;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using static Fms.Shared.Http.ApiResponses;

namespace Fms.Catalog.Endpoints;

internal static class CatalogEndpoints
{
    internal static void MapSemesters(this IEndpointRouteBuilder routes) =>
        routes.MapGet("/api/v1/semesters", async (HttpContext http, SemesterStore semesters, CancellationToken ct) =>
        {
            http.Response.Headers.CacheControl = "no-store";
            return Results.Ok(await semesters.ListAsync(ct));
        }).RequireAuthorization();

    internal static void MapCourses(this IEndpointRouteBuilder routes)
    {
        var api = routes.MapGroup("/api/v1/courses").RequireAuthorization();

        api.MapGet("", async ([AsParameters] CourseQuery query, HttpContext http, CourseStore courses, CancellationToken ct) =>
        {
            http.Response.Headers.CacheControl = "no-store";
            if (GetScope(http) is not { } scope) return Forbidden();
            if (CourseFilter.Read(query) is not { } filter) return Error(400, "Bộ lọc hoặc số trang không hợp lệ.");
            return Results.Ok(await courses.FindAsync(filter, scope, ct));
        });

        api.MapGet("/options", async (HttpContext http, CourseStore courses, CancellationToken ct) =>
        {
            http.Response.Headers.CacheControl = "no-store";
            return GetScope(http) is { } scope ? Results.Ok(await courses.ListOptionsAsync(scope, ct)) : Forbidden();
        });
    }

    private static CourseScope? GetScope(HttpContext http) => CourseScope.For(http.Features.Get<ICurrentUser>()!.Active);
}
