using Fms.Accounts.Data;
using Fms.Accounts.Models;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using static Fms.Shared.Http.ApiResponses;

namespace Fms.Accounts.Endpoints;

internal static class AccessAdministration
{
    internal static void MapAdministration(this IEndpointRouteBuilder routes)
    {
        var api = routes.MapGroup("/api/v1").RequireAuthorization();

        api.MapGet("/users", async ([AsParameters] UserQuery query, HttpContext http, UserDirectory users, CancellationToken ct) =>
        {
            http.Response.Headers.CacheControl = "no-store";
            var active = FmsAuthentication.GetSession(http).ActiveAssignment;
            if (active.Role is not ("Admin" or "Dean")) return Forbidden();
            if (UserFilter.Read(query) is not { } filter) return Error(400, "Bộ lọc hoặc số trang không hợp lệ.");
            return Results.Ok(await users.FindAsync(filter, active.FacultyId, ct));
        });

        api.MapPatch("/users/{id:guid}/status", async (Guid id, StatusRequest input, HttpContext http, AccessStore store, CancellationToken ct) =>
        {
            if (!IsAppRequest(http)) return MissingHeader();
            var session = FmsAuthentication.GetSession(http);
            if (session.ActiveAssignment.Role != "Admin") return Forbidden();
            if (input.Status is not ("ACTIVE" or "BLOCKED")) return Error(400, "Trạng thái không hợp lệ.");
            if (id == session.Id) return Error(403, "Bạn không thể khóa tài khoản của chính mình.");

            return await store.SetStatusAsync(id, input.Status, GetActor(http), ct) switch
            {
                AccessChange.Done => Results.NoContent(),
                AccessChange.Forbidden => Forbidden(),
                _ => Error(404, "Không tìm thấy tài khoản."),
            };
        });

        api.MapPost("/users/{id:guid}/assignments", async (Guid id, GrantRequest input, HttpContext http, AccessStore store, CancellationToken ct) =>
        {
            if (!IsAppRequest(http)) return MissingHeader();
            var session = FmsAuthentication.GetSession(http);
            if (session.ActiveAssignment.Role != "Admin") return Forbidden();
            if (id == session.Id) return Error(403, "Bạn không thể tự cấp quyền cho mình. Hãy nhờ một Admin IT khác.");
            if (input.Role is null || !RoleNames.All.Contains(input.Role)) return Error(400, "Vai trò không hợp lệ.");

            var grant = input with
            {
                FacultyId = input.Role == "Admin" ? null : input.FacultyId,
                DepartmentId = input.Role is "DepartmentHead" or "Lecturer" ? input.DepartmentId : null,
                Portfolio = input.Role == "ViceDean" ? input.Portfolio : null,
            };
            if ((grant.Role != "Admin" && (grant.FacultyId is null || grant.FacultyId == Guid.Empty)) ||
                (grant.Role == "DepartmentHead" && grant.DepartmentId is null) ||
                (grant.Role == "ViceDean" && grant.Portfolio is not ("training" or "research" or "facilities")))
                return Error(400, "Chọn Khoa và phạm vi phù hợp với vai trò.");

            return await store.GrantAsync(id, grant, GetActor(http), ct) switch
            {
                GrantResult.Granted => Results.NoContent(),
                GrantResult.Forbidden => Forbidden(),
                GrantResult.DepartmentOutsideFaculty => Error(400, "Bộ môn không thuộc Khoa đã chọn."),
                GrantResult.Missing => Error(404, "Không tìm thấy tài khoản hoặc Khoa."),
                _ => Error(409, "Quyền này đã được cấp."),
            };
        });

        api.MapPost("/users/lecturer-roles", async (HttpContext http, AccessStore store, CancellationToken ct) =>
        {
            if (!IsAppRequest(http)) return MissingHeader();
            if (FmsAuthentication.GetSession(http).ActiveAssignment.Role != "Admin") return Forbidden();
            return await store.GrantLecturersAsync(GetActor(http), ct) is { } granted ? Results.Ok(new { granted }) : Forbidden();
        });

        api.MapDelete("/assignments/{id:guid}", async (Guid id, HttpContext http, AccessStore store, CancellationToken ct) =>
        {
            if (!IsAppRequest(http)) return MissingHeader();
            if (FmsAuthentication.GetSession(http).ActiveAssignment.Role != "Admin") return Forbidden();

            return await store.RevokeAsync(id, GetActor(http), ct) switch
            {
                AccessChange.Done => Results.NoContent(),
                AccessChange.Forbidden => Forbidden(),
                _ => Error(404, "Không tìm thấy quyền này."),
            };
        });
    }
}
