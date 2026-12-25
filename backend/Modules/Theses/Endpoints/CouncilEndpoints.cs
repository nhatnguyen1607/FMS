using Fms.Shared.Http;
using Fms.Theses.Data;
using Fms.Theses.Models;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using static Fms.Shared.Http.ApiResponses;
using static Fms.Theses.Endpoints.ThesisRequests;

namespace Fms.Theses.Endpoints;

internal static class CouncilEndpoints
{
    internal static void MapCouncils(this IEndpointRouteBuilder routes)
    {
        var api = routes.MapGroup("/api/v1/thesis-councils").RequireAuthorization();

        api.MapGet("", ([AsParameters] CouncilQuery query, HttpContext http, CouncilReader councils, CancellationToken ct) =>
            ReadAsync(http, AnyRole, async scope => CouncilFilter.Read(query) is { } filter
                ? Results.Ok(await councils.FindAsync(filter, scope, ct))
                : Error(400, "Bộ lọc hoặc số trang không hợp lệ.")));

        api.MapGet("/{id:guid}", (Guid id, HttpContext http, CouncilReader councils, CancellationToken ct) =>
            ReadAsync(http, AnyRole, async scope => await councils.FindOneAsync(id, scope, ct) is { } council
                ? Results.Ok(council)
                : Answer(Missing.Council)));

        api.MapGet("/candidates", (Guid semesterId, Guid? councilId, HttpContext http, CouncilReader councils, CancellationToken ct) =>
            ReadAsync(http, scope => scope.IsHead, async scope =>
                Results.Ok(await councils.FindCandidatesAsync(semesterId, councilId, scope, ct))));

        api.MapPost("", (CouncilInput input, HttpContext http, CouncilStore councils, CancellationToken ct) =>
            ChangeAsync(http, scope => scope.IsHead, async scope => input.Read(out var content) is { } problem
                ? Error(400, problem)
                : AnswerNew(await councils.CreateAsync(input.SemesterId ?? Guid.Empty, content!, scope, GetActor(http), ct))));

        api.MapPut("/{id:guid}", (Guid id, CouncilInput input, HttpContext http, CouncilStore councils, CancellationToken ct) =>
            ChangeAsync(http, scope => scope.IsHead, async scope => input.Read(out var content) is { } problem
                ? Error(400, problem)
                : Answer(await councils.EditAsync(id, content!, new(input.Version), scope, GetActor(http), ct))));

        api.MapPost("/{id:guid}/submit", (Guid id, VersionInput input, HttpContext http, CouncilStore councils, CancellationToken ct) =>
            ChangeAsync(http, scope => scope.IsHead, async scope =>
                Answer(await councils.SubmitAsync(id, new(input.Version), scope, GetActor(http), ct))));

        api.MapPost("/{id:guid}/approve", (Guid id, VersionInput input, HttpContext http, CouncilStore councils, CancellationToken ct) =>
            ChangeAsync(http, scope => scope.CanReview, async scope =>
                Answer(await councils.ApproveAsync(id, new(input.Version), scope, GetActor(http), ct))));

        api.MapPost("/{id:guid}/reject", (Guid id, ReasonInput input, HttpContext http, CouncilStore councils, CancellationToken ct) =>
            ChangeAsync(http, scope => scope.CanReview, async scope => input.TryRead(out var reason)
                ? Answer(await councils.RejectAsync(id, reason, new(input.Version), scope, GetActor(http), ct))
                : Error(400, ReasonInput.Problem)));

        api.MapPost("/{id:guid}/reopen", (Guid id, ReasonInput input, HttpContext http, CouncilStore councils, CancellationToken ct) =>
            ChangeAsync(http, scope => scope.CanReview, async scope => input.TryRead(out var reason)
                ? Answer(await councils.ReopenAsync(id, reason, new(input.Version), scope, GetActor(http), ct))
                : Error(400, ReasonInput.Problem)));
    }
}
