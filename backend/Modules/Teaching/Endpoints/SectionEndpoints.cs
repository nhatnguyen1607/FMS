using Fms.Teaching.Data;
using Fms.Teaching.Models;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using static Fms.Shared.Http.ApiResponses;
using static Fms.Teaching.Endpoints.TeachingRequests;

namespace Fms.Teaching.Endpoints;

internal static class SectionEndpoints
{
    internal static void MapSections(this IEndpointRouteBuilder routes)
    {
        routes.MapPost("/api/v1/teaching-plans/{id:guid}/sections",
            (Guid id, SectionInput input, HttpContext http, SectionStore sections, CancellationToken ct) =>
                ChangeAsync(http, scope => scope.CanEnterSections, async scope =>
                {
                    if (!input.TryRead(out var content, out var error)) return Error(400, error);
                    var (sectionId, refusal) = await sections.AddAsync(id, content, scope, GetActor(http), ct);
                    return refusal is null ? Results.Ok(new { id = sectionId }) : Answer(refusal);
                })).RequireAuthorization();

        var api = routes.MapGroup("/api/v1/course-sections/{id:guid}").RequireAuthorization();

        api.MapPut("", (Guid id, SectionInput input, HttpContext http, SectionStore sections, CancellationToken ct) =>
            ChangeAsync(http, scope => scope.CanEnterSections, async scope => input.TryRead(out var content, out var error)
                ? Answer(await sections.ChangeAsync(id, content, scope, GetActor(http), ct))
                : Error(400, error)));

        api.MapDelete("", (Guid id, HttpContext http, SectionStore sections, CancellationToken ct) =>
            ChangeAsync(http, scope => scope.CanEnterSections, async scope =>
                Answer(await sections.DeleteAsync(id, scope, GetActor(http), ct))));

        api.MapGet("/candidates", (Guid id, HttpContext http, TeachingReader teaching, CancellationToken ct) =>
            ReadAsync(http, async scope => !scope.CanAssign ? Forbidden()
                : await teaching.FindCandidatesAsync(id, scope, ct) is { } candidates ? Results.Ok(candidates)
                : Answer(Refusal.MissingSection)));

        api.MapPut("/assignments", (Guid id, AssignmentInput input, HttpContext http, AssignmentStore assignments, CancellationToken ct) =>
            ChangeAsync(http, scope => scope.CanAssign, async scope => input.TryRead(out var content)
                ? Answer(await assignments.ChangeAsync(id, content, scope, GetActor(http), ct))
                : Error(400, ReasonInput.Problem)));
    }
}
