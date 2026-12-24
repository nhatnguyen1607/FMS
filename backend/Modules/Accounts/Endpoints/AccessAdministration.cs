using Fms.Accounts.Data;
using Fms.Accounts.Models;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using static Fms.Shared.Http.ApiResponses;

namespace Fms.Accounts.Endpoints;

internal static class AccessAdministration
{
    private static readonly HashSet<string> Roles = ["Admin", "Dean", "ViceDean", "DepartmentHead", "Lecturer", "Secretary"];
    private static readonly HashSet<string> DelegatedRoles = ["ViceDean", "DepartmentHead", "Lecturer", "Secretary"];

    internal static void MapAdministration(this IEndpointRouteBuilder routes)
    {
        var api = routes.MapGroup("/api/v1/administration").RequireAuthorization();

        api.MapGet("/overview", async (HttpContext http, AccountStore store, CancellationToken ct) =>
        {
            var session = FmsAuthentication.GetSession(http);
            if (session.ActiveAssignment.Role is not ("Admin" or "Dean")) return Results.Forbid();
            http.Response.Headers.CacheControl = "no-store";
            return Results.Ok(await store.ReadOverviewAsync(session.ActiveAssignment.FacultyId, ct));
        });

        api.MapPost("/assignments", async (GrantRequest input, HttpContext http, AccountStore store, CancellationToken ct) =>
        {
            if (!IsAppRequest(http)) return Results.BadRequest();
            var session = FmsAuthentication.GetSession(http);
            var active = session.ActiveAssignment;
            if (active.Role is not ("Admin" or "Dean")) return Results.Forbid();
            if (input.Role is null || !Roles.Contains(input.Role)) return Error(400, "Vai trò không hợp lệ.");
            if (active.Role == "Dean" && (!DelegatedRoles.Contains(input.Role) ||
                (input.FacultyId is not null && active.FacultyId != input.FacultyId) || input.UserId == session.Id))
                return Results.Forbid();

            var grant = input with
            {
                FacultyId = input.Role == "Admin" ? null : input.FacultyId,
                DepartmentId = input.Role == "DepartmentHead" ? input.DepartmentId : null,
                Portfolio = input.Role == "ViceDean" ? input.Portfolio : null,
            };
            if ((grant.Role != "Admin" && (grant.FacultyId is null || grant.FacultyId == Guid.Empty)) ||
                (grant.Role == "DepartmentHead" && grant.DepartmentId is null) ||
                (grant.Role == "ViceDean" && grant.Portfolio is not ("training" or "research")))
                return Error(400, "Chọn Khoa và phạm vi phù hợp với vai trò.");

            return await store.GrantAsync(grant, session.Id, active.FacultyId, ct) switch
            {
                204 => Results.NoContent(),
                400 => Error(400, "Bộ môn không thuộc Khoa đã chọn."),
                404 => Error(404, "Không tìm thấy tài khoản hoặc Khoa."),
                _ => Error(409, "Quyền này đã được cấp."),
            };
        });

        api.MapDelete("/assignments/{id:guid}", async (Guid id, HttpContext http, AccountStore store, CancellationToken ct) =>
        {
            if (!IsAppRequest(http)) return Results.BadRequest();
            var session = FmsAuthentication.GetSession(http);
            if (session.ActiveAssignment.Role is not ("Admin" or "Dean")) return Results.Forbid();

            return await store.RevokeAsync(id, session.Id, session.ActiveAssignment.FacultyId, ct) switch
            {
                204 => Results.NoContent(),
                403 => Results.Forbid(),
                _ => Error(404, "Quyền này không tồn tại trong phạm vi bạn quản lý."),
            };
        });
    }
}
