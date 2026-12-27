using Fms.Files.Interfaces;
using Fms.Shared.Http;
using Fms.Shared.Interfaces;
using Fms.Syllabuses.Data;
using Fms.Syllabuses.Models;
using Fms.Teaching.Interfaces;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using static Fms.Shared.Http.ApiResponses;

namespace Fms.Syllabuses.Endpoints;

internal static class SyllabusEndpoints
{
    internal static void MapSyllabuses(this IEndpointRouteBuilder routes)
    {
        var api = routes.MapGroup("/api/v1/syllabuses").RequireAuthorization();
        MapReading(api);
        MapWriting(api);
        MapReviewing(api);
    }

    private static void MapReading(RouteGroupBuilder api)
    {
        api.MapGet("", ([AsParameters] CourseQuery query, HttpContext http, SyllabusReader syllabuses, CancellationToken ct) =>
            ReadAsync(http, async scope => CourseFilter.Read(query) is { } filter
                ? Results.Ok(await syllabuses.FindAsync(filter, scope, ct))
                : Error(400, "Bộ lọc hoặc số trang không hợp lệ.")));

        api.MapGet("/export", ([AsParameters] CourseQuery query, HttpContext http, SyllabusReader syllabuses, CancellationToken ct) =>
            SyllabusScope.CanExport(http.Features.Get<ICurrentUser>()!.Active)
                ? ReadAsync(http, scope => SyllabusExport.ReadAsync(query, http, syllabuses, scope, ct))
                : Task.FromResult(Forbidden()));

        api.MapGet("/courses/{courseId:guid}", (Guid courseId, HttpContext http, SyllabusReader syllabuses, CancellationToken ct) =>
            ReadAsync(http, async scope => await syllabuses.FindCourseAsync(courseId, scope, ct) is { } course
                ? Results.Ok(course)
                : Answer(SyllabusRules.Missing)));

        api.MapGet("/{id:guid}/file", (Guid id, HttpContext http, SyllabusReader syllabuses, CancellationToken ct) =>
            ReadAsync(http, async scope => await syllabuses.OpenFileAsync(id, scope, ct) is { } file
                ? await PdfUpload.SendAsync(http, file, "syllabuses", id)
                : Answer(SyllabusRules.Missing)));
    }

    private static void MapWriting(RouteGroupBuilder api)
    {
        api.MapPost("/courses/{courseId:guid}", (Guid courseId, HttpContext http, DraftStore drafts, CancellationToken ct) =>
            ChangeAsync(http, scope => scope.CanWrite, scope => PdfUpload.WithFileAsync(http, async document =>
                SyllabusInput.Read(http.Request.Form, out var input) is { } wrong
                    ? Error(400, wrong)
                    : AnswerNew(await drafts.CreateAsync(courseId, input!.Content, document, scope, GetActor(http), ct)), ct)))
            .WithMetadata(new PdfUpload.AnySize());

        api.MapPut("/{id:guid}", (Guid id, HttpContext http, DraftStore drafts, CancellationToken ct) =>
            ChangeAsync(http, scope => scope.CanWrite, scope => PdfUpload.WithFileIfSentAsync(http, async document =>
                SyllabusInput.Read(http.Request.Form, out var input) is { } wrong
                    ? Error(400, wrong)
                    : Answer(await drafts.EditAsync(id, input!.Content, document, input.Version, scope, GetActor(http), ct)), ct)))
            .WithMetadata(new PdfUpload.AnySize());

        api.MapPost("/{id:guid}/submit", (Guid id, VersionInput input, HttpContext http, DraftStore drafts, CancellationToken ct) =>
            ChangeAsync(http, scope => scope.CanWrite, async scope =>
                Answer(await drafts.SubmitAsync(id, new(input.Version), scope, GetActor(http), ct))));
    }

    private static void MapReviewing(RouteGroupBuilder api)
    {
        api.MapPost("/{id:guid}/approve", (Guid id, VersionInput input, HttpContext http, ReviewStore reviews, CancellationToken ct) =>
            ChangeAsync(http, scope => scope.CanReview, async scope =>
                Answer(await reviews.ApproveAsync(id, new(input.Version), scope, GetActor(http), ct))));

        api.MapPost("/{id:guid}/return", (Guid id, ReasonInput input, HttpContext http, ReviewStore reviews, CancellationToken ct) =>
            ChangeAsync(http, scope => scope.CanReview, async scope => input.TryRead(out var reason)
                ? Answer(await reviews.ReturnAsync(id, reason, new(input.Version), scope, GetActor(http), ct))
                : Error(400, ReasonInput.Problem)));
    }

    private static async Task<IResult> ReadAsync(HttpContext http, Func<SyllabusScope, Task<IResult>> read)
    {
        http.Response.Headers.CacheControl = "no-store";
        return await GetScopeAsync(http) is { } scope ? await read(scope) : Forbidden();
    }

    private static async Task<IResult> ChangeAsync(HttpContext http, Func<SyllabusScope, bool> isAllowed, Func<SyllabusScope, Task<IResult>> change)
    {
        if (!IsAppRequest(http)) return MissingHeader();
        return await GetScopeAsync(http) is { } scope && isAllowed(scope) ? await change(scope) : Forbidden();
    }

    private static Task<SyllabusScope?> GetScopeAsync(HttpContext http)
    {
        var user = http.Features.Get<ICurrentUser>()!;
        var taughtCourses = http.RequestServices.GetRequiredService<ITaughtCourses>();
        return SyllabusScope.ForAsync(user.Active, () => taughtCourses.ReadAsync(user.Id, http.RequestAborted));
    }
}
