using Fms.Files.Interfaces;
using Fms.Research.Data;
using Fms.Research.Models;
using Fms.Shared.Http;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using static Fms.Shared.Http.ApiResponses;
using static Fms.Research.Endpoints.ProposalEndpoints;

namespace Fms.Research.Endpoints;

internal static class ConferenceEndpoints
{
    internal static void MapConferences(this IEndpointRouteBuilder routes)
    {
        var api = routes.MapProposals<ConferenceReader>("/api/v1/conferences", ProposalSql.Conferences);
        api.MapPost("", (HttpContext http, ConferenceChanges changes) =>
            WriteAsync(http, request => PdfUpload.WithFileAsync(http, async file =>
                Created(await changes.SaveAsync(request, null, http.Request.Form, file)), request.Ct))).WithMetadata(new PdfUpload.AnySize());
        api.MapPut("/{id:guid}", (Guid id, HttpContext http, ConferenceChanges changes) =>
            WriteAsync(http, request => PdfUpload.WithFileIfSentAsync(http, async file =>
                Answer((await changes.SaveAsync(request, id, http.Request.Form, file)).Refusal), request.Ct))).WithMetadata(new PdfUpload.AnySize());
        api.MapPost("/{id:guid}/proceedings", (Guid id, HttpContext http, ConferenceChanges changes) =>
            WriteAsync(http, request => PdfUpload.WithFileAsync(http, async file =>
                Answer((await changes.ProceedingsAsync(request, id, VersionCheck.From(http.Request.Form["version"]), file)).Refusal),
                request.Ct))).WithMetadata(new PdfUpload.AnySize());
        api.MapDownload("/{id:guid}/plan", ProposalSql.Conferences, "plan_file_id", plan: true);
        api.MapDownload("/{id:guid}/proceedings", ProposalSql.Conferences, "proceedings_file_id");
    }
}
