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
        var api = routes.MapGroup("/api/v1/course-sections/{id:guid}").RequireAuthorization();

        api.MapGet("/candidates", (Guid id, HttpContext http, TeachingReader teaching, CancellationToken ct) =>
            ReadAsync(http, async scope => !scope.CanAssign && !scope.CanReview ? Forbidden()
                : await teaching.FindCandidatesAsync(id, scope, ct) is { } candidates ? Results.Ok(candidates)
                : Answer(Refusal.MissingSection)));

        api.MapPut("/assignments", (Guid id, AssignmentInput input, HttpContext http, AssignmentStore assignments, CancellationToken ct) =>
            ChangeAsync(http, scope => scope.CanAssign, async scope => input.TryRead(out var content)
                ? Answer(await assignments.ChangeAsync(id, content, input.Version, scope, GetActor(http), ct))
                : Error(400, ReasonInput.Problem)));

        api.MapPost("/replace-lecturer", (Guid id, ReplacementInput input, HttpContext http, AssignmentStore assignments, CancellationToken ct) =>
            ChangeAsync(http, scope => scope.CanReview, async scope =>
                input.LecturerId is not { } lecturer ? Error(400, "Hãy chọn giảng viên mới cho lớp.")
                : !new ReasonInput(input.Reason).TryRead(out var reason) ? Error(400, ReasonInput.Problem)
                : Answer(await assignments.ReplaceAsync(id, lecturer, reason, input.Version, scope, GetActor(http), ct))));
    }
}
