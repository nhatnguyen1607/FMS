using Fms.Faculties.Data;
using Fms.Shared.Interfaces;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using static Fms.Shared.Http.ApiResponses;

namespace Fms.Faculties.Endpoints;

/// <summary>Only lists. The school offices own faculties and departments.</summary>
internal static class FacultyAdministration
{
    internal static void MapFacultyAdministration(this IEndpointRouteBuilder routes)
    {
        routes.MapGet("/api/v1/faculties", (HttpContext http, FacultyStore store, CancellationToken ct) =>
            ListAsync(http, scope => store.ListAsync(scope, ct))).RequireAuthorization();
        routes.MapGet("/api/v1/departments", (HttpContext http, DepartmentStore store, CancellationToken ct) =>
            ListAsync(http, scope => store.ListAsync(scope, ct))).RequireAuthorization();
    }

    /// <summary>The scope is the Dean's faculty, or null for an Admin, who works for the whole school.</summary>
    private static async Task<IResult> ListAsync<T>(HttpContext http, Func<Guid?, Task<List<T>>> list)
    {
        http.Response.Headers.CacheControl = "no-store";
        var active = http.Features.Get<ICurrentUser>()!.Active;
        return active.Role is "Admin" or "Dean" ? Results.Ok(await list(active.FacultyId)) : Forbidden();
    }
}
