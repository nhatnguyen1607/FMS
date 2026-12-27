using Fms.Shared.Interfaces;
using Fms.Teaching.Data;
using Fms.Teaching.Models;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using static Fms.Shared.Http.ApiResponses;
using static Fms.Teaching.Endpoints.TeachingRequests;

namespace Fms.Teaching.Endpoints;

internal static class PlanEndpoints
{
    internal static void MapPlans(this IEndpointRouteBuilder routes)
    {
        var api = routes.MapGroup("/api/v1/teaching-plans").RequireAuthorization();

        api.MapGet("", ([AsParameters] PlanQuery query, HttpContext http, TeachingReader teaching, CancellationToken ct) =>
            ReadAsync(http, async scope => PlanFilter.Read(query) is { } filter
                ? Results.Ok(await teaching.FindPlansAsync(filter, scope, ct))
                : Error(400, "Bộ lọc hoặc số trang không hợp lệ.")));

        api.MapGet("/{id:guid}", (Guid id, HttpContext http, TeachingReader teaching, CancellationToken ct) =>
            ReadAsync(http, async scope => await teaching.FindPlanAsync(id, scope, ct) is { } plan
                ? Results.Ok(plan)
                : Answer(Refusal.MissingPlan)));

        api.MapGet("/{id:guid}/export", (Guid id, HttpContext http, TeachingReader teaching, CancellationToken ct) =>
            ReadAsync(http, scope => PlanExport.ReadAsync(id, http, teaching, scope, ct)));

        api.MapPost("/open", (OpenInput input, HttpContext http, PlanStore plans, CancellationToken ct) =>
            ChangeAsync(http, scope => scope.CanOpen, async scope =>
            {
                var (opened, refusal) = await plans.OpenAsync(input.SemesterId ?? Guid.Empty, scope, GetActor(http), ct);
                return refusal is null ? Results.Ok(new { opened }) : Answer(refusal);
            }));

        api.MapPost("/{id:guid}/submit", (Guid id, VersionInput? input, HttpContext http, PlanStore plans, CancellationToken ct) =>
            ChangeAsync(http, scope => scope.CanAssign, async scope => Answer(await plans.SubmitAsync(id, input?.Version, scope, GetActor(http), ct))));

        api.MapPost("/{id:guid}/approve", (Guid id, VersionInput input, HttpContext http, PlanStore plans, CancellationToken ct) =>
            ChangeAsync(http, scope => scope.CanReview, async scope => Answer(await plans.ApproveAsync(id, input.Version, scope, GetActor(http), ct))));

        api.MapPost("/{id:guid}/reject", (Guid id, ReasonInput input, HttpContext http, PlanStore plans, CancellationToken ct) =>
            ChangeAsync(http, scope => scope.CanReview, async scope => input.TryRead(out var reason)
                ? Answer(await plans.RejectAsync(id, reason, input.Version, scope, GetActor(http), ct))
                : Error(400, ReasonInput.Problem)));

        api.MapPost("/{id:guid}/reopen", (Guid id, ReasonInput input, HttpContext http, PlanStore plans, CancellationToken ct) =>
            ChangeAsync(http, scope => scope.CanReview, async scope => input.TryRead(out var reason)
                ? Answer(await plans.ReopenAsync(id, reason, input.Version, scope, GetActor(http), ct))
                : Error(400, ReasonInput.Problem)));
    }

    internal static void MapMyTeaching(this IEndpointRouteBuilder routes) =>
        routes.MapGet("/api/v1/my-teaching", async (Guid semesterId, HttpContext http, TeachingReader teaching, CancellationToken ct) =>
        {
            http.Response.Headers.CacheControl = "no-store";
            var user = http.Features.Get<ICurrentUser>()!;
            if (!PlanScope.HasOwnTeaching(user.Active)) return Forbidden();
            return await teaching.FindOwnAsync(user.Id, semesterId, ct) is { } own ? Results.Ok(own) : Error(404, "Không tìm thấy học kỳ.");
        }).RequireAuthorization();
}
