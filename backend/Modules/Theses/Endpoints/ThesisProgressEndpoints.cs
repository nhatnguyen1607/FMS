using Fms.Files.Interfaces;
using Fms.Theses.Data;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Metadata;
using Microsoft.AspNetCore.Routing;
using static Fms.Shared.Http.ApiResponses;
using static Fms.Theses.Endpoints.ThesisRequests;

namespace Fms.Theses.Endpoints;

internal static class ThesisProgressEndpoints
{
    /// <summary>A little more than the largest file, for the rest of the form.</summary>
    private const long LargestUpload = 21 * 1024 * 1024;

    internal static void MapThesisProgress(this IEndpointRouteBuilder routes)
    {
        var api = routes.MapGroup("/api/v1/theses/{id:guid}").RequireAuthorization();

        api.MapPost("/outline-approval", (Guid id, HttpContext http, ProgressStore progress, CancellationToken ct) =>
            ChangeAsync(http, scope => scope.CanTeach, async scope =>
                Answer(await progress.ApproveOutlineAsync(id, scope, GetActor(http), ct))));

        api.MapPut("/draft", (Guid id, HttpContext http, ProgressStore progress, CancellationToken ct) =>
            ChangeAsync(http, scope => scope.CanTeach, async scope =>
            {
                var (file, problem) = await ReadFileAsync(http, ct);
                if (file is null) return problem!;
                await using var content = file.OpenReadStream();
                return Answer(await progress.SubmitDraftAsync(id, new(file.FileName, content), scope, GetActor(http), ct));
            })).WithMetadata(new UploadLimit());

        api.MapGet("/draft", (Guid id, HttpContext http, ProgressStore progress, CancellationToken ct) =>
            ReadAsync(http, AnyRole, async scope =>
            {
                if (await progress.OpenDraftAsync(id, scope, ct) is not { } draft) return Error(404, "Không tìm thấy bản thảo trong phạm vi của bạn.");
                http.Response.Headers.XContentTypeOptions = "nosniff";
                return Results.File(draft.Content, draft.ContentType, draft.Name);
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
                ? Answer(await progress.FailAsync(id, reason, scope, GetActor(http), ct))
                : Error(400, ReasonInput.Problem)));
    }

    private static async Task<(IFormFile? File, IResult? Problem)> ReadFileAsync(HttpContext http, CancellationToken ct)
    {
        if (!http.Request.HasFormContentType) return (null, Error(400, "Hãy chọn một tệp PDF."));
        try
        {
            var form = await http.Request.ReadFormAsync(ct);
            return form.Files is [{ Length: > 0 } file] ? (file, null) : (null, Error(400, "Hãy chọn một tệp PDF."));
        }
        catch (BadHttpRequestException problem) when (problem.StatusCode == StatusCodes.Status413PayloadTooLarge)
        {
            return (null, Error(413, "Tệp lớn hơn 20 MB. Hãy giảm dung lượng rồi tải lại."));
        }
        catch (Exception problem) when (problem is BadHttpRequestException or InvalidDataException)
        {
            return (null, Error(400, "Không đọc được tệp. Hãy chọn lại tệp PDF."));
        }
    }

    private sealed class UploadLimit : IRequestSizeLimitMetadata
    {
        public long? MaxRequestBodySize => LargestUpload;
    }
}
