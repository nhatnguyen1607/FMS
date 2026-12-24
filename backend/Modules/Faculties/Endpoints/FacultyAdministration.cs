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
    internal sealed record FacultyInput(string? Name);

    internal static void MapFacultyAdministration(this IEndpointRouteBuilder routes)
    {
        var api = routes.MapGroup("/api/v1/faculties").RequireAuthorization();

        api.MapGet("", async (HttpContext http, FacultyStore store, CancellationToken ct) =>
        {
            http.Response.Headers.CacheControl = "no-store";
            var active = http.Features.Get<ICurrentUser>()!.Active;
            if (active.Role is not ("Admin" or "Dean")) return Forbidden();
            return Results.Ok(await store.ListAsync(active.FacultyId, ct));
        });

        api.MapPost("", (FacultyInput input, HttpContext http, FacultyStore store, CancellationToken ct) =>
            SaveAsync(input, http, async name => await store.CreateAsync(name, GetActor(http), ct)));

        api.MapPut("/{id:guid}", (Guid id, FacultyInput input, HttpContext http, FacultyStore store, CancellationToken ct) =>
            SaveAsync(input, http, name => store.RenameAsync(id, name, GetActor(http), ct)));

        api.MapDelete("/{id:guid}", async (Guid id, HttpContext http, FacultyStore store, CancellationToken ct) =>
        {
            if (!IsAppRequest(http)) return MissingHeader();
            if (!IsAdmin(http)) return Forbidden();
            return await store.DeleteAsync(id, GetActor(http), ct) switch
            {
                Deletion.Deleted => Results.NoContent(),
                Deletion.InUse => Error(409, "Khoa đang được dùng trong phân quyền hoặc dữ liệu nghiệp vụ. Cần xử lý các liên kết đó trước khi xóa Khoa."),
                _ => MissingFaculty(),
            };
        });
    }

    private static async Task<IResult> SaveAsync(FacultyInput input, HttpContext http, Func<string, Task<Faculty?>> save)
    {
        if (!IsAppRequest(http)) return MissingHeader();
        if (!IsAdmin(http)) return Forbidden();
        if (NameInput.Read(input.Name) is not { } name) return Error(400, "Tên Khoa cần từ 2 đến 150 ký tự.");
        try
        {
            return await save(name) is { } faculty ? Results.Ok(faculty) : MissingFaculty();
        }
        catch (PostgresException ex) when (ex.SqlState == PostgresErrorCodes.UniqueViolation)
        {
            return Error(409, "Tên Khoa đã tồn tại.");
        }
    }

    private static bool IsAdmin(HttpContext http) => http.Features.Get<ICurrentUser>()!.Active.Role == "Admin";

    private static IResult MissingFaculty() => Error(404, "Không tìm thấy Khoa.");
}
