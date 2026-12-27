using Fms.Files.Interfaces;
using Fms.Research.Data;
using Fms.Research.Models;
using Fms.Shared.Http;
using Fms.Shared.Interfaces;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using static Fms.Shared.Http.ApiResponses;

namespace Fms.Research.Endpoints;

internal static class OutputEndpoints
{
    private static readonly Func<ResearchScope, bool> AnyRole = _ => true;

    internal static void MapOutputs(this IEndpointRouteBuilder routes)
    {
        var api = routes.MapGroup("/api/v1/research-outputs").RequireAuthorization();
        MapReading(api);
        MapDeclaring(api);
        MapReviewing(api);
    }

    private static void MapReading(RouteGroupBuilder api)
    {
        api.MapGet("", ([AsParameters] OutputQuery query, HttpContext http, OutputReader outputs, CancellationToken ct) =>
            ReadAsync(http, AnyRole, async scope => OutputFilter.Read(query) is { } filter
                ? Results.Ok(await outputs.FindAsync(filter, scope, ct))
                : Error(400, "Bộ lọc hoặc số trang không hợp lệ.")));

        api.MapGet("/export", ([AsParameters] OutputQuery query, HttpContext http, OutputReader outputs, CancellationToken ct) =>
            ReadAsync(http, scope => scope.CanExport, scope => OutputExport.ReadAsync(query, http, outputs, scope, ct)));

        api.MapGet("/{id:guid}", (Guid id, HttpContext http, OutputReader outputs, CancellationToken ct) =>
            ReadAsync(http, AnyRole, async scope => await outputs.FindOneAsync(id, scope, ct) is { } output
                ? Results.Ok(output)
                : Answer(OutputRules.Missing)));

        api.MapGet("/{id:guid}/evidence", (Guid id, HttpContext http, OutputReader outputs, CancellationToken ct) =>
            ReadAsync(http, AnyRole, async scope => await outputs.OpenEvidenceAsync(id, scope, ct) is { } evidence
                ? await PdfUpload.SendAsync(http, evidence, "research_outputs", id)
                : Error(404, "Không tìm thấy minh chứng trong phạm vi của bạn.")));

        api.MapGet("/departments", (HttpContext http, OutputReader outputs, CancellationToken ct) =>
            ReadAsync(http, scope => scope.SeesOthers, async scope => Results.Ok(await outputs.ReadDepartmentsAsync(scope, ct))));

        api.MapGet("/requests", (HttpContext http, OutputReader outputs, CancellationToken ct) =>
            ReadAsync(http, AnyRole, async scope => Results.Ok(await outputs.OwnRequestsAsync(scope.UserId, ct))));

        api.MapGet("/matches", (short academicYear, string? title, string? doiOrCode, HttpContext http, OutputReader outputs, CancellationToken ct) =>
            ReadAsync(http, scope => scope.CanDeclare, async scope => Results.Ok(await outputs.FindMatchesAsync(academicYear,
                WorkText.ReadTitle(title?.Replace("\0", "")), WorkText.ReadCode(doiOrCode?.Replace("\0", "")), scope.UserId, ct))));
    }

    private static void MapDeclaring(RouteGroupBuilder api)
    {
        api.MapPost("", (HttpContext http, DeclarationStore outputs, CancellationToken ct) =>
            ChangeAsync(http, scope => scope.CanDeclare, _ => PdfUpload.WithFileAsync(http, async evidence =>
                DeclarationInput.Read(http.Request.Form, out var input) is { } wrong
                    ? Error(400, wrong)
                    : AnswerNew(await outputs.DeclareAsync(input!.Content, input.Role, evidence, GetActor(http), ct)), ct)))
            .WithMetadata(new PdfUpload.AnySize());

        api.MapPut("/{id:guid}", (Guid id, HttpContext http, DeclarationStore outputs, CancellationToken ct) =>
            ChangeAsync(http, scope => scope.CanDeclare, scope => PdfUpload.WithFileIfSentAsync(http, async evidence =>
                DeclarationInput.Read(http.Request.Form, out var input) is { } wrong
                    ? Error(400, wrong)
                    : Answer(await outputs.EditAsync(id, input!.Content, input.Role, evidence, input.Version, scope, GetActor(http), ct)), ct)))
            .WithMetadata(new PdfUpload.AnySize());

        api.MapPost("/{id:guid}/join", (Guid id, JoinInput input, HttpContext http, DeclarationStore outputs, CancellationToken ct) =>
            ChangeAsync(http, scope => scope.CanDeclare, async scope => input.Role is { } role && AuthorRole.All.Contains(role)
                ? Answer(await outputs.JoinAsync(id, role, scope, GetActor(http), ct))
                : Error(400, "Hãy chọn vai trò tác giả của bạn.")));

        api.MapPost("/{id:guid}/authors/{lecturerId:guid}/confirm",
            (Guid id, Guid lecturerId, VersionInput input, HttpContext http, DeclarationStore outputs, CancellationToken ct) =>
                ChangeAsync(http, AnyRole, async scope =>
                    Answer(await outputs.DecideAsync(id, lecturerId, true, new(input.Version), scope, GetActor(http), ct))));

        api.MapPost("/{id:guid}/authors/{lecturerId:guid}/decline",
            (Guid id, Guid lecturerId, VersionInput input, HttpContext http, DeclarationStore outputs, CancellationToken ct) =>
                ChangeAsync(http, AnyRole, async scope =>
                    Answer(await outputs.DecideAsync(id, lecturerId, false, new(input.Version), scope, GetActor(http), ct))));

        api.MapDelete("/{id:guid}/join", (Guid id, HttpContext http, DeclarationStore outputs, CancellationToken ct) =>
            ChangeAsync(http, AnyRole, async scope => Answer(await outputs.LeaveAsync(id, scope, GetActor(http), ct))));
    }

    private static void MapReviewing(RouteGroupBuilder api)
    {
        api.MapPost("/{id:guid}/verify", (Guid id, VersionInput input, HttpContext http, ReviewStore reviews, CancellationToken ct) =>
            ChangeAsync(http, scope => scope.CanVerify, async scope =>
                Answer(await reviews.VerifyAsync(id, new(input.Version), scope, GetActor(http), ct))));

        api.MapPost("/{id:guid}/approve", (Guid id, VersionInput input, HttpContext http, ReviewStore reviews, CancellationToken ct) =>
            ChangeAsync(http, scope => scope.CanApprove, async scope =>
                Answer(await reviews.ApproveAsync(id, new(input.Version), scope, GetActor(http), ct))));

        api.MapPost("/{id:guid}/return", (Guid id, ReasonInput input, HttpContext http, ReviewStore reviews, CancellationToken ct) =>
            ChangeAsync(http, scope => scope.CanVerify || scope.CanApprove, async scope => input.TryRead(out var reason)
                ? Answer(await reviews.ReturnAsync(id, reason, new(input.Version), scope, GetActor(http), ct))
                : Error(400, ReasonInput.Problem)));
    }

    private static async Task<IResult> ReadAsync(HttpContext http, Func<ResearchScope, bool> isAllowed, Func<ResearchScope, Task<IResult>> read)
    {
        http.Response.Headers.CacheControl = "no-store";
        return GetScope(http) is { } scope && isAllowed(scope) ? await read(scope) : Forbidden();
    }

    private static async Task<IResult> ChangeAsync(HttpContext http, Func<ResearchScope, bool> isAllowed, Func<ResearchScope, Task<IResult>> change)
    {
        if (!IsAppRequest(http)) return MissingHeader();
        return GetScope(http) is { } scope && isAllowed(scope) ? await change(scope) : Forbidden();
    }

    private static ResearchScope? GetScope(HttpContext http)
    {
        var user = http.Features.Get<ICurrentUser>()!;
        return ResearchScope.For(user.Id, user.Active);
    }
}
