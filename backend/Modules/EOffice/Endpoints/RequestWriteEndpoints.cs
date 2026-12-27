using Fms.EOffice.Data;
using Fms.Files.Interfaces;
using Fms.Shared.Http;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using static Fms.EOffice.Endpoints.EOfficeEndpoints;
using static Fms.Shared.Http.ApiResponses;

namespace Fms.EOffice.Endpoints;

internal static class RequestWriteEndpoints
{
    internal static void MapRequestWrites(this RouteGroupBuilder api)
    {
        api.MapPost("", (HttpContext http, RequestStore requests, CancellationToken ct) =>
            ChangeAsync(http, scope => scope.CanCreate
                ? WithFormAsync(http, async (input, upload) =>
                    AnswerNew(await requests.CreateAsync(input, upload, scope, GetActor(http), ct)), ct)
                : Task.FromResult(Forbidden())))
            .WithMetadata(new PdfUpload.AnySize());

        api.MapPut("/{id:guid}", (Guid id, HttpContext http, RequestStore requests, CancellationToken ct) =>
            ChangeAsync(http, scope => scope.CanCreate
                ? WithFormAsync(http, async (input, upload) =>
                    Answer(await requests.EditAsync(id, input, upload, scope, GetActor(http), ct)), ct)
                : Task.FromResult(Forbidden())))
            .WithMetadata(new PdfUpload.AnySize());

        api.MapPost("/{id:guid}/submit", (Guid id, VersionInput input, HttpContext http, RequestStore requests, CancellationToken ct) =>
            ChangeAsync(http, async scope => Answer(await requests.SubmitAsync(id, new(input.Version), scope, GetActor(http), ct))));
        api.MapPost("/{id:guid}/withdraw", (Guid id, VersionInput input, HttpContext http, RequestStore requests, CancellationToken ct) =>
            ChangeAsync(http, async scope => Answer(await requests.WithdrawAsync(id, new(input.Version), scope, GetActor(http), ct))));
        api.MapPost("/{id:guid}/approve", (Guid id, VersionInput input, HttpContext http, RequestDecisions decisions, CancellationToken ct) =>
            ChangeAsync(http, async scope => Answer(await decisions.DecideAsync(id, new(input.Version), null, scope, GetActor(http), ct))));
        api.MapPost("/{id:guid}/reject", (Guid id, ReasonInput input, HttpContext http, RequestDecisions decisions, CancellationToken ct) =>
            ChangeAsync(http, async scope => Answer(await decisions.DecideAsync(id, new(input.Version), input, scope, GetActor(http), ct))));
        api.MapPost("/{id:guid}/cancel", (Guid id, ReasonInput input, HttpContext http, RequestCancellations cancellations, CancellationToken ct) =>
            ChangeAsync(http, async scope => Answer(await cancellations.AskAsync(id, new(input.Version), input, scope, GetActor(http), ct))));
        api.MapPost("/{id:guid}/cancel/approve", (Guid id, VersionInput input, HttpContext http, RequestCancellations cancellations, CancellationToken ct) =>
            ChangeAsync(http, async scope => Answer(await cancellations.ConfirmAsync(id, new(input.Version), scope, GetActor(http), ct))));
        api.MapPost("/{id:guid}/cancel/reject", (Guid id, ReasonInput input, HttpContext http, RequestCancellations cancellations, CancellationToken ct) =>
            ChangeAsync(http, async scope => Answer(await cancellations.RefuseAsync(id, new(input.Version), input, scope, GetActor(http), ct))));
    }

    private static Task<IResult> WithFormAsync(HttpContext http, Func<RequestInput, UploadedFile?, Task<IResult>> write, CancellationToken ct) =>
        PdfUpload.WithFileIfSentAsync(http, upload => write(new(http.Request.Form), upload), ct);
}
