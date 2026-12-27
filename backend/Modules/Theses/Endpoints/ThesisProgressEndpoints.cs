using Fms.Files.Interfaces;
using Fms.Shared.Http;
using Fms.Theses.Data;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using static Fms.Shared.Http.ApiResponses;
using static Fms.Theses.Endpoints.ThesisRequests;

namespace Fms.Theses.Endpoints;

internal static class ThesisProgressEndpoints
{
    internal static void MapThesisProgress(this IEndpointRouteBuilder routes)
    {
        var api = routes.MapGroup("/api/v1/theses/{id:guid}").RequireAuthorization();

        api.MapPost("/outline-approval", (Guid id, VersionInput? input, HttpContext http, ProgressStore progress, CancellationToken ct) =>
            ChangeAsync(http, scope => scope.CanTeach, async scope =>
                Answer(await progress.ApproveOutlineAsync(id, new(input?.Version), scope, GetActor(http), ct))));

        api.MapPut("/draft", (Guid id, HttpContext http, ProgressStore progress, CancellationToken ct) =>
            ChangeAsync(http, scope => scope.CanTeach, scope => PdfUpload.WithFileAsync(http, async draft =>
            {
                var form = await http.Request.ReadFormAsync(ct);
                return Answer(await progress.SubmitDraftAsync(id, draft, VersionCheck.From(form["version"]), scope, GetActor(http), ct));
            }, ct)))
            .WithMetadata(new PdfUpload.AnySize());

        api.MapGet("/draft", (Guid id, HttpContext http, ProgressStore progress, CancellationToken ct) =>
            ReadAsync(http, AnyRole, async scope =>
            {
                if (await progress.OpenDraftAsync(id, scope, ct) is not { } draft) return Error(404, "Không tìm thấy bản thảo trong phạm vi của bạn.");
                return await PdfUpload.SendAsync(http, draft, "theses", id);
            }));

        api.MapPut("/plagiarism", (Guid id, PlagiarismInput input, HttpContext http, ProgressStore progress, CancellationToken ct) =>
            ChangeAsync(http, scope => scope.IsSecretary, async scope => input.TryRead(out var rate)
                ? Answer(await progress.SavePlagiarismAsync(id, rate, new(input.Version), scope, GetActor(http), ct))
                : Error(400, "Tỷ lệ trùng lặp cần từ 0 đến 100, tối đa hai chữ số thập phân.")));

        api.MapPut("/scores", (Guid id, ScoresInput input, HttpContext http, ProgressStore progress, CancellationToken ct) =>
            ChangeAsync(http, scope => scope.CanTeach, async scope => input.TryRead(out var scores)
                ? Answer(await progress.SaveScoresAsync(id, scores, new(input.Version), scope, GetActor(http), ct))
                : Error(400, "Hãy nhập đủ ba điểm từ 0 đến 10, tối đa hai chữ số thập phân.")));

        api.MapPost("/fail", (Guid id, ReasonInput input, HttpContext http, ProgressStore progress, CancellationToken ct) =>
            ChangeAsync(http, scope => scope.IsSecretary, async scope => input.TryRead(out var reason)
                ? Answer(await progress.FailAsync(id, reason, new(input.Version), scope, GetActor(http), ct))
                : Error(400, ReasonInput.Problem)));

        api.MapPost("/undo-fail", (Guid id, ReasonInput input, HttpContext http, ProgressStore progress, CancellationToken ct) =>
            ChangeAsync(http, scope => scope.CanReview, async scope => input.TryRead(out var reason)
                ? Answer(await progress.UndoFailAsync(id, reason, new(input.Version), scope, GetActor(http), ct))
                : Error(400, ReasonInput.Problem)));

        api.MapPost("/cancel", (Guid id, ReasonInput input, HttpContext http, RegistrationStore theses, CancellationToken ct) =>
            ChangeAsync(http, scope => scope.CanRegister, async scope => input.TryRead(out var reason)
                ? Answer(await theses.CancelAsync(id, reason, new(input.Version), scope, GetActor(http), ct))
                : Error(400, ReasonInput.Problem)));
    }
}
