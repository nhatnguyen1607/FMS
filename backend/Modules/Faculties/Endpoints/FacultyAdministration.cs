using Fms.Faculties.Data;
using Fms.Shared.Interfaces;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Npgsql;
using static Fms.Shared.Http.ApiResponses;

namespace Fms.Faculties.Endpoints;

internal static class FacultyAdministration
{
    internal record FacultyInput(string? Name);

    internal static void MapFacultyAdministration(this IEndpointRouteBuilder routes)
    {
        var api = routes.MapGroup("/api/v1/administration/faculties").RequireAuthorization();
        api.MapPost("", (FacultyInput input, HttpContext http, FacultyStore store, CancellationToken ct) =>
            SaveFaculty(input, null, http, store, ct));
        api.MapPut("/{id:guid}", (Guid id, FacultyInput input, HttpContext http, FacultyStore store, CancellationToken ct) =>
            SaveFaculty(input, id, http, store, ct));
        api.MapDelete("/{id:guid}", async (Guid id, HttpContext http, FacultyStore store, CancellationToken ct) =>
        {
            if (!IsAppRequest(http)) return Results.BadRequest();
            if (http.Features.Get<ICurrentUser>()?.Active.Role != "Admin") return Results.Forbid();
            return await store.DeleteFacultyAsync(id, ct) switch
            {
                FacultyDeletion.Deleted => Results.NoContent(),
                FacultyDeletion.InUse => Error(409, "Khoa đang được dùng trong phân quyền hoặc dữ liệu nghiệp vụ. Cần xử lý các liên kết đó trước khi xóa Khoa."),
                _ => Results.NotFound(),
            };
        });
    }

    private static async Task<IResult> SaveFaculty(FacultyInput input, Guid? id, HttpContext http, FacultyStore store, CancellationToken ct)
    {
        if (!IsAppRequest(http)) return Results.BadRequest();
        if (http.Features.Get<ICurrentUser>()?.Active.Role != "Admin") return Results.Forbid();
        var name = input.Name?.Trim();
        if (name is null || name.Length is < 2 or > 150) return Error(400, "Tên Khoa cần từ 2 đến 150 ký tự.");
        try
        {
            var faculty = await store.SaveFacultyAsync(id, name, ct);
            return faculty is null ? Results.NotFound() : Results.Ok(faculty);
        }
        catch (PostgresException ex) when (ex.SqlState == PostgresErrorCodes.UniqueViolation)
        { return Error(409, "Tên Khoa đã tồn tại."); }
    }
}
