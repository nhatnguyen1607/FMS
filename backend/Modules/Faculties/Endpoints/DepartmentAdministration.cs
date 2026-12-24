using Fms.Faculties.Data;
using Fms.Shared.Interfaces;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Npgsql;
using static Fms.Shared.Http.ApiResponses;

namespace Fms.Faculties.Endpoints;

internal static class DepartmentAdministration
{
    private const string MissingDepartment = "Không tìm thấy Bộ môn.";

    internal sealed record NewDepartmentInput(Guid FacultyId, string? Name);
    internal sealed record DepartmentInput(string? Name);

    internal static void MapDepartmentAdministration(this IEndpointRouteBuilder routes)
    {
        var api = routes.MapGroup("/api/v1/departments").RequireAuthorization();

        api.MapGet("", async (HttpContext http, DepartmentStore store, CancellationToken ct) =>
        {
            http.Response.Headers.CacheControl = "no-store";
            if (!CanManage(http)) return Forbidden();
            return Results.Ok(await store.ListAsync(GetScope(http), ct));
        });

        api.MapPost("", async (NewDepartmentInput input, HttpContext http, DepartmentStore store, CancellationToken ct) =>
        {
            if (!IsAppRequest(http)) return MissingHeader();
            if (!CanManage(http) || (GetScope(http) is { } scope && scope != input.FacultyId)) return Forbidden();
            return await SaveAsync(input.Name, "Không tìm thấy Khoa.",
                name => store.CreateAsync(input.FacultyId, name, GetActor(http), ct));
        });

        api.MapPut("/{id:guid}", async (Guid id, DepartmentInput input, HttpContext http, DepartmentStore store, CancellationToken ct) =>
        {
            if (!IsAppRequest(http)) return MissingHeader();
            if (!CanManage(http)) return Forbidden();
            return await SaveAsync(input.Name, MissingDepartment,
                name => store.RenameAsync(id, name, GetScope(http), GetActor(http), ct));
        });

        api.MapDelete("/{id:guid}", async (Guid id, HttpContext http, DepartmentStore store, CancellationToken ct) =>
        {
            if (!IsAppRequest(http)) return MissingHeader();
            if (!CanManage(http)) return Forbidden();
            return await store.DeleteAsync(id, GetScope(http), GetActor(http), ct) switch
            {
                Deletion.Deleted => Results.NoContent(),
                Deletion.InUse => Error(409, "Bộ môn đang có người làm việc hoặc Trưởng Bộ môn. Hãy thu hồi quyền Trưởng Bộ môn và chuyển mọi người sang Bộ môn khác trước khi xóa."),
                _ => Error(404, MissingDepartment),
            };
        });
    }

    private static async Task<IResult> SaveAsync(string? input, string missing, Func<string, Task<Department?>> save)
    {
        if (NameInput.Read(input) is not { } name) return Error(400, "Tên Bộ môn cần từ 2 đến 150 ký tự.");
        try
        {
            return await save(name) is { } department ? Results.Ok(department) : Error(404, missing);
        }
        catch (PostgresException ex) when (ex.SqlState == PostgresErrorCodes.UniqueViolation)
        {
            return Error(409, "Tên Bộ môn đã tồn tại trong Khoa.");
        }
    }

    private static bool CanManage(HttpContext http) => http.Features.Get<ICurrentUser>()!.Active.Role is "Admin" or "Dean";

    /// <summary>The Dean's faculty, or null for an Admin, who works for the whole school.</summary>
    private static Guid? GetScope(HttpContext http) => http.Features.Get<ICurrentUser>()!.Active.FacultyId;
}
