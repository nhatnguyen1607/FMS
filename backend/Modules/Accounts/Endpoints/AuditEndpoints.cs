using Fms.Accounts.Data;
using Fms.Accounts.Models;
using Fms.Shared.Infrastructure;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using static Fms.Shared.Http.ApiResponses;

namespace Fms.Accounts.Endpoints;

internal static class AuditEndpoints
{
    internal static void MapAuditLogs(this IEndpointRouteBuilder routes) =>
        routes.MapGet("/api/v1/audit-logs", ReadAsync).RequireAuthorization();

    private static async Task<IResult> ReadAsync([AsParameters] AuditQuery query, HttpContext http, AuditReader audit,
        RecordNameLookup names, CancellationToken ct)
    {
        http.Response.Headers.CacheControl = "no-store";
        if (FmsAuthentication.GetSession(http).ActiveAssignment.Role != "Admin") return Forbidden();
        if (AuditFilter.Read(query) is not { } filter || (filter.RecordType is { } type and not AuditFilter.EveryType && !names.Knows(type)))
            return Error(400, "Bộ lọc hoặc số trang không hợp lệ.");
        if (filter.From > filter.To) return Error(400, "Ngày bắt đầu phải trước ngày kết thúc.");
        return Results.Ok(await audit.FindAsync(filter, ct));
    }
}
