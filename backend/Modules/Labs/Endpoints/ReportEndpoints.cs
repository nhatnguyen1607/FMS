using Fms.Labs.Data;
using Fms.Labs.Models;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using static Fms.Labs.Endpoints.LabEndpoints;
using static Fms.Shared.Http.ApiResponses;

namespace Fms.Labs.Endpoints;

internal static class ReportEndpoints
{
    private static readonly string[] Statuses = ["NEW", "IN_PROGRESS", "DONE", "OPEN"];

    internal static void MapReports(this RouteGroupBuilder api)
    {
        var reports = api.MapGroup("/reports");
        reports.MapGet("", (HttpContext http, ReportReader reader, CancellationToken ct) =>
            ReadUseAsync(http, async scope => LabFilter.Read(http.Request.Query, Statuses) is { } filter
                ? Results.Ok(await reader.ListAsync(filter, scope, ct)) : BadFilter()));
        reports.MapPost("", (ReportInput input, HttpContext http, ReportChanges store, CancellationToken ct) =>
            WriteAsync(http, LabRules.CanReport, async scope => AnswerNew(await store.CreateAsync(input, scope, GetActor(http), ct))));
        reports.MapPost("/{id:guid}/start", (Guid id, HandlingInput input, HttpContext http, ReportChanges store, CancellationToken ct) =>
            WriteAsync(http, LabRules.CanHandle, async scope => Answer(await store.HandleAsync(id, input, false, scope, GetActor(http), ct))));
        reports.MapPost("/{id:guid}/finish", (Guid id, HandlingInput input, HttpContext http, ReportChanges store, CancellationToken ct) =>
            WriteAsync(http, LabRules.CanHandle, async scope => Answer(await store.HandleAsync(id, input, true, scope, GetActor(http), ct))));
    }
}
