using Fms.EOffice.Data;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using static Fms.EOffice.Endpoints.EOfficeEndpoints;
using static Fms.Shared.Http.ApiResponses;

namespace Fms.EOffice.Endpoints;

internal static class DelegationEndpoints
{
    internal static void MapDelegations(this RouteGroupBuilder api)
    {
        var delegations = api.MapGroup("/delegations");
        delegations.MapGet("", (HttpContext http, DelegationStore store, CancellationToken ct) =>
            ReadAsync(http, async scope => scope.Active.IsDeanInPerson ? Results.Ok(await store.ReadAsync(scope, ct)) : Forbidden()));
        delegations.MapPost("", (DelegationInput input, HttpContext http, DelegationStore store, CancellationToken ct) =>
            ChangeAsync(http, async scope => scope.Active.IsDeanInPerson
                ? AnswerNew(await store.CreateAsync(input, scope, GetActor(http), ct)) : Forbidden()));
        delegations.MapPost("/{id:guid}/end", (Guid id, HttpContext http, DelegationStore store, CancellationToken ct) =>
            ChangeAsync(http, async scope => scope.Active.IsDeanInPerson
                ? Answer(await store.EndAsync(id, scope, GetActor(http), ct)) : Forbidden()));
    }
}
