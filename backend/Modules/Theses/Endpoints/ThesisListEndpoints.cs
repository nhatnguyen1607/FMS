using Fms.Shared.Http;
using Fms.Theses.Data;
using Fms.Theses.Models;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using static Fms.Shared.Http.ApiResponses;
using static Fms.Shared.Http.QueryValues;
using static Fms.Theses.Endpoints.ThesisRequests;

namespace Fms.Theses.Endpoints;

internal static class ThesisListEndpoints
{
    internal static void MapThesisList(this IEndpointRouteBuilder routes)
    {
        var api = routes.MapGroup("/api/v1/theses").RequireAuthorization();

        api.MapGet("", ([AsParameters] ThesisQuery query, HttpContext http, ThesisReader theses, CancellationToken ct) =>
            ReadAsync(http, AnyRole, async scope => ThesisFilter.Read(query) is { } filter
                ? Results.Ok(await theses.FindAsync(filter, scope, ct))
                : Error(400, "Bộ lọc hoặc số trang không hợp lệ.")));

        api.MapGet("/export", ([AsParameters] ThesisQuery query, HttpContext http, ThesisReader theses, CancellationToken ct) =>
            ReadAsync(http, scope => scope.CanExport, scope => ThesisExport.ReadAsync(query, http, theses, scope, ct)));

        api.MapGet("/{id:guid}", (Guid id, HttpContext http, ThesisReader theses, CancellationToken ct) =>
            ReadAsync(http, AnyRole, async scope => await theses.FindOneAsync(id, scope, ct) is { } thesis
                ? Results.Ok(thesis)
                : Answer(Missing.Thesis)));

        api.MapGet("/options", (HttpContext http, ThesisReader theses, CancellationToken ct) =>
            ReadAsync(http, AnyRole, async scope => Results.Ok(await theses.ReadOptionsAsync(scope, ct))));

        api.MapGet("/students", (Guid semesterId, string? search, HttpContext http, ThesisReader theses, CancellationToken ct) =>
            ReadAsync(http, scope => scope.CanRegister, async scope => TryReadSearch(search, out var text)
                ? Results.Ok(await theses.FindStudentsAsync(text, semesterId, scope, ct))
                : Error(400, "Nội dung tìm kiếm không hợp lệ.")));

        api.MapGet("/lecturers", (Guid semesterId, HttpContext http, ThesisReader theses, CancellationToken ct) =>
            ReadAsync(http, scope => scope.CanRegister, async scope => await theses.FindLecturersAsync(semesterId, scope, ct) is { } lecturers
                ? Results.Ok(lecturers)
                : Error(404, "Không tìm thấy học kỳ.")));

        api.MapPost("", (RegistrationInput input, HttpContext http, RegistrationStore theses, CancellationToken ct) =>
            ChangeAsync(http, scope => scope.CanRegister, async scope => input.Read(out var content) is { } problem
                ? Error(400, problem)
                : AnswerNew(await theses.RegisterAsync(content!, scope, GetActor(http), ct))));

        api.MapPut("/deadlines", (DeadlinesInput input, HttpContext http, RegistrationStore theses, CancellationToken ct) =>
            ChangeAsync(http, scope => scope.IsSecretary, async scope =>
            {
                if (!DeadlineInput.IsValid(input.Dates)) return Error(400, DeadlineInput.Problem);
                var (changed, refusal) = await theses.SetDeadlinesAsync(input.SemesterId ?? Guid.Empty, input.Dates, new(input.Version), scope, GetActor(http), ct);
                return refusal is null ? Results.Ok(new { changed }) : Answer(refusal);
            }));

        api.MapPut("/{id:guid}", (Guid id, TopicInput input, HttpContext http, RegistrationStore theses, CancellationToken ct) =>
            ChangeAsync(http, scope => scope.CanRegister, async scope => input.Read(out var topic) is { } problem
                ? Error(400, problem)
                : Answer(await theses.EditAsync(id, topic!, new(input.Version), scope, GetActor(http), ct))));

        api.MapPut("/{id:guid}/reviewer", (Guid id, ReviewerInput input, HttpContext http, RegistrationStore theses, CancellationToken ct) =>
            ChangeAsync(http, scope => scope.IsHead, async scope => input.ReviewerId is { } reviewer
                ? Answer(await theses.ChooseReviewerAsync(id, reviewer, new(input.Version), scope, GetActor(http), ct))
                : Error(400, "Hãy chọn giảng viên phản biện.")));
    }
}
