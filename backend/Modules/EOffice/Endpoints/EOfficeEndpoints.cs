using Fms.EOffice.Models;
using Fms.Shared.Interfaces;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using static Fms.Shared.Http.ApiResponses;

namespace Fms.EOffice.Endpoints;

internal static class EOfficeEndpoints
{
    internal static void MapEOfficeEndpoints(this IEndpointRouteBuilder routes)
    {
        var api = routes.MapGroup("/api/v1").RequireAuthorization();
        var requests = api.MapGroup("/requests");
        requests.MapRequestReads();
        requests.MapRequestWrites();
        api.MapDelegations();
    }

    internal static Task<IResult> ReadAsync(HttpContext http, Func<RequestScope, Task<IResult>> read)
    {
        http.Response.Headers.CacheControl = "no-store";
        return WithScopeAsync(http, read);
    }

    internal static Task<IResult> ChangeAsync(HttpContext http, Func<RequestScope, Task<IResult>> write) =>
        IsAppRequest(http) ? WithScopeAsync(http, write) : Task.FromResult(MissingHeader());

    private static Task<IResult> WithScopeAsync(HttpContext http, Func<RequestScope, Task<IResult>> run) =>
        http.Features.Get<ICurrentUser>() is { Active.Role: not "Admin" } user ? run(new(user.Id, user.Active)) : Task.FromResult(Forbidden());
}
