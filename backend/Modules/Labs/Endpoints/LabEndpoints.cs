using Fms.Labs.Models;
using Fms.Shared.Interfaces;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using static Fms.Shared.Http.ApiResponses;

namespace Fms.Labs.Endpoints;

internal static class LabEndpoints
{
    internal static void MapLabEndpoints(this IEndpointRouteBuilder routes)
    {
        var api = routes.MapGroup("/api/v1/labs").RequireAuthorization();
        api.MapRooms();
        api.MapBookings();
        api.MapReports();
    }

    internal static Task<IResult> ReadAsync(HttpContext http, Func<LabScope, Task<IResult>> read)
    {
        http.Response.Headers.CacheControl = "no-store";
        return WithScopeAsync(http, read);
    }

    /// <summary>Bookings and damage reports, which not everybody who sees a room may read.</summary>
    internal static Task<IResult> ReadUseAsync(HttpContext http, Func<LabScope, Task<IResult>> read) =>
        ReadAsync(http, scope => LabRules.SeesUse(scope) ? read(scope) : Task.FromResult(Forbidden()));

    internal static Task<IResult> WriteAsync(HttpContext http, Func<LabScope, bool> allowed, Func<LabScope, Task<IResult>> write) =>
        IsAppRequest(http) ? WithScopeAsync(http, scope => allowed(scope) ? write(scope) : Task.FromResult(Forbidden()))
            : Task.FromResult(MissingHeader());

    private static Task<IResult> WithScopeAsync(HttpContext http, Func<LabScope, Task<IResult>> run) =>
        http.Features.Get<ICurrentUser>() is { } user && new LabScope(user.Id, user.Active) is { Allowed: true } scope
            ? run(scope) : Task.FromResult(Forbidden());
}
