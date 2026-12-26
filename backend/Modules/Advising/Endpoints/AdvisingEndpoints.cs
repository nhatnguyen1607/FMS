using Fms.Advising.Models;
using Fms.Shared.Interfaces;
using Microsoft.AspNetCore.Http;
using static Fms.Shared.Http.ApiResponses;

namespace Fms.Advising.Endpoints;

internal static class AdvisingEndpoints
{
    internal static Task<IResult> ReadAsync(HttpContext http, Func<AdvisingScope, bool> allowed, Func<AdvisingScope, Task<IResult>> run)
    {
        http.Response.Headers.CacheControl = "no-store";
        return WithScopeAsync(http, allowed, run);
    }

    internal static Task<IResult> WriteAsync(HttpContext http, Func<AdvisingScope, Task<IResult>> run) =>
        IsAppRequest(http) ? WithScopeAsync(http, AdvisingRules.Writer, run) : Task.FromResult(MissingHeader());

    private static Task<IResult> WithScopeAsync(HttpContext http, Func<AdvisingScope, bool> allowed, Func<AdvisingScope, Task<IResult>> run) =>
        http.Features.Get<ICurrentUser>() is { } user && new AdvisingScope(user.Id, user.Active) is { } scope
            && allowed(scope) ? run(scope) : Task.FromResult(Forbidden());
}
