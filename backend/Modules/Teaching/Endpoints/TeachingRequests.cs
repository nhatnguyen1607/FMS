using Fms.Shared.Interfaces;
using Fms.Teaching.Models;
using Microsoft.AspNetCore.Http;
using static Fms.Shared.Http.ApiResponses;

namespace Fms.Teaching.Endpoints;

/// <summary>The checks that every teaching endpoint starts with.</summary>
internal static class TeachingRequests
{
    internal static async Task<IResult> ReadAsync(HttpContext http, Func<PlanScope, Task<IResult>> read)
    {
        http.Response.Headers.CacheControl = "no-store";
        return GetScope(http) is { } scope ? await read(scope) : Forbidden();
    }

    internal static async Task<IResult> ChangeAsync(HttpContext http, Func<PlanScope, bool> isAllowed, Func<PlanScope, Task<IResult>> change)
    {
        if (!IsAppRequest(http)) return MissingHeader();
        return GetScope(http) is { } scope && isAllowed(scope) ? await change(scope) : Forbidden();
    }

    internal static IResult Answer(Refusal? refusal) =>
        refusal is null ? Results.NoContent() : Error(refusal.Status, refusal.Message);

    private static PlanScope? GetScope(HttpContext http) => PlanScope.For(http.Features.Get<ICurrentUser>()!.Active);
}
