using Fms.Lecturers.Data;
using Fms.Lecturers.Models;
using Fms.Shared.Interfaces;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using static Fms.Shared.Http.ApiResponses;

namespace Fms.Lecturers.Endpoints;

internal static class LecturerDirectoryEndpoints
{
    internal static void MapLecturerDirectory(this IEndpointRouteBuilder routes)
    {
        var api = routes.MapGroup("/api/v1/lecturers").RequireAuthorization();

        api.MapGet("", async ([AsParameters] LecturerQuery query, HttpContext http, LecturerDirectory lecturers, CancellationToken ct) =>
        {
            http.Response.Headers.CacheControl = "no-store";
            if (GetScope(http) is not { } scope) return Forbidden();
            if (LecturerFilter.Read(query) is not { } filter) return Error(400, "Bộ lọc hoặc số trang không hợp lệ.");
            return Results.Ok(await lecturers.FindAsync(filter, scope, ct));
        });

        api.MapGet("/export", LecturerExport.ReadAsync);

        api.MapGet("/departments", async (HttpContext http, LecturerDirectory lecturers, CancellationToken ct) =>
        {
            http.Response.Headers.CacheControl = "no-store";
            if (GetScope(http) is not { } scope) return Forbidden();
            return Results.Ok(await lecturers.ListDepartmentsAsync(scope, ct));
        });

        api.MapGet("/{userId:guid}", async (Guid userId, HttpContext http, LecturerDirectory lecturers, CancellationToken ct) =>
        {
            http.Response.Headers.CacheControl = "no-store";
            return await lecturers.FindAccessAsync(userId, http.Features.Get<ICurrentUser>()!, ct) is { } access &&
                await lecturers.FindProfileAsync(userId, access, ct) is { } profile
                ? Results.Ok(profile)
                : MissingLecturer();
        });
    }

    internal static IResult MissingLecturer() => Error(404, "Không tìm thấy giảng viên.");

    private static LecturerScope? GetScope(HttpContext http) => LecturerScope.For(http.Features.Get<ICurrentUser>()!.Active);
}
