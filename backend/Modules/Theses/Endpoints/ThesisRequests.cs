using Fms.Shared.Interfaces;
using Fms.Theses.Models;
using Microsoft.AspNetCore.Http;
using static Fms.Shared.Http.ApiResponses;

namespace Fms.Theses.Endpoints;

/// <summary>The checks that every thesis endpoint starts with.</summary>
internal static class ThesisRequests
{
    internal static readonly Func<ThesisScope, bool> AnyRole = _ => true;

    internal static async Task<IResult> ReadAsync(HttpContext http, Func<ThesisScope, bool> isAllowed, Func<ThesisScope, Task<IResult>> read)
    {
        http.Response.Headers.CacheControl = "no-store";
        return GetScope(http) is { } scope && isAllowed(scope) ? await read(scope) : Forbidden();
    }

    internal static async Task<IResult> ChangeAsync(HttpContext http, Func<ThesisScope, bool> isAllowed, Func<ThesisScope, Task<IResult>> change)
    {
        if (!IsAppRequest(http)) return MissingHeader();
        return GetScope(http) is { } scope && isAllowed(scope) ? await change(scope) : Forbidden();
    }

    private static ThesisScope? GetScope(HttpContext http)
    {
        var user = http.Features.Get<ICurrentUser>()!;
        return ThesisScope.For(user.Id, user.Active);
    }
}
