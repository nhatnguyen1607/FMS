using Fms.Accounts.Data;
using Fms.Accounts.Models;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using static Fms.Shared.Http.ApiResponses;

namespace Fms.Accounts.Endpoints;

internal static class AccessAdministration
{
    private static readonly HashSet<string> DelegatedRoles = ["ViceDean", "DepartmentHead", "Lecturer", "Secretary"];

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
            var active = session.ActiveAssignment;
            if (active.Role is not ("Admin" or "Dean")) return Forbidden();
            if (input.Role is null || !RoleNames.All.Contains(input.Role)) return Error(400, "Vai trò không hợp lệ.");
            if (active.Role == "Dean" && (!DelegatedRoles.Contains(input.Role) ||
                (input.FacultyId is not null && active.FacultyId != input.FacultyId) || id == session.Id))
                return Forbidden();

            var grant = input with
            {
                FacultyId = input.Role == "Admin" ? null : input.FacultyId,
                DepartmentId = input.Role is "DepartmentHead" or "Lecturer" ? input.DepartmentId : null,
                Portfolio = input.Role == "ViceDean" ? input.Portfolio : null,
            };
            if ((grant.Role != "Admin" && (grant.FacultyId is null || grant.FacultyId == Guid.Empty)) ||
                (grant.Role == "DepartmentHead" && grant.DepartmentId is null) ||
                (grant.Role == "ViceDean" && grant.Portfolio is not ("training" or "research")))
                return Error(400, "Chọn Khoa và phạm vi phù hợp với vai trò.");

            return await store.GrantAsync(id, grant, GetActor(http), active.FacultyId, ct) switch
            {
                GrantResult.Granted => Results.NoContent(),
                GrantResult.DepartmentOutsideFaculty => Error(400, "Bộ môn không thuộc Khoa đã chọn."),
                GrantResult.Missing => Error(404, "Không tìm thấy tài khoản hoặc Khoa."),
                GrantResult.WorksInAnotherFaculty => Error(409, "Người này đang thuộc Bộ môn của Khoa khác. Hãy liên hệ Admin IT."),
                _ => Error(409, "Quyền này đã được cấp."),
            };
        });

        api.MapDelete("/assignments/{id:guid}", async (Guid id, HttpContext http, AccessStore store, CancellationToken ct) =>
        {
            if (!IsAppRequest(http)) return MissingHeader();
            var active = FmsAuthentication.GetSession(http).ActiveAssignment;
            if (active.Role is not ("Admin" or "Dean")) return Forbidden();

            return await store.RevokeAsync(id, GetActor(http), active.FacultyId, ct) switch
            {
                AccessChange.Done => Results.NoContent(),
                AccessChange.Forbidden => Forbidden(),
                _ => Error(404, "Quyền này không tồn tại trong phạm vi bạn quản lý."),
            };
        });
    }
}
