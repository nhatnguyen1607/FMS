using Fms.Catalog.Data;
using Fms.Catalog.Models;
using Fms.Shared.Interfaces;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Npgsql;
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

        api.MapPost("", (CourseInput input, HttpContext http, CourseStore courses, CancellationToken ct) =>
            ChangeAsync(http, scope => SaveAsync(input, async content =>
                input.DepartmentId is { } department && await courses.AddAsync(department, content, scope, GetActor(http), ct) is { } id
                    ? Results.Ok(new { id })
                    : Error(400, "Hãy chọn Bộ môn và chuyên ngành thuộc Khoa của bạn."))));

        api.MapPut("/{id:guid}", (Guid id, CourseInput input, HttpContext http, CourseStore courses, CancellationToken ct) =>
            ChangeAsync(http, scope => SaveAsync(input, async content =>
                await courses.ChangeAsync(id, content, scope, GetActor(http), ct) ? Results.NoContent() : MissingCourse())));

        api.MapDelete("/{id:guid}", (Guid id, HttpContext http, CourseStore courses, CancellationToken ct) =>
            ChangeAsync(http, async scope =>
            {
                try
                {
                    return await courses.DeleteAsync(id, scope, GetActor(http), ct) ? Results.NoContent() : MissingCourse();
                }
                catch (PostgresException ex) when (ex.SqlState == PostgresErrorCodes.ForeignKeyViolation)
                {
                    return Error(409, "Học phần đang có lớp trong bản phân công nên chưa thể xóa.");
                }
            }));
    }

    private static async Task<IResult> ChangeAsync(HttpContext http, Func<CourseScope, Task<IResult>> change)
    {
        if (!IsAppRequest(http)) return MissingHeader();
        return GetScope(http) is { CanChange: true } scope ? await change(scope) : Forbidden();
    }

    private static async Task<IResult> SaveAsync(CourseInput input, Func<CourseContent, Task<IResult>> save)
    {
        if (!input.TryRead(out var content, out var error)) return Error(400, error);
        try
        {
            return await save(content);
        }
        catch (PostgresException ex) when (ex.ConstraintName == CourseStore.DuplicateCode)
        {
            return Error(409, $"Mã học phần {content.Code} đã có trong hệ thống.");
        }
    }

    private static IResult MissingCourse() => Error(404, "Không tìm thấy học phần.");

    private static CourseScope? GetScope(HttpContext http) => CourseScope.For(http.Features.Get<ICurrentUser>()!.Active);
}
