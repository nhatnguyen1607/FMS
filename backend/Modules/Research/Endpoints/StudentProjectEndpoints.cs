using Fms.Files.Interfaces;
using Fms.Research.Data;
using Fms.Research.Models;
using Fms.Shared.Http;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using static Fms.Shared.Http.ApiResponses;
using Npgsql;
using static Fms.Research.Endpoints.ProposalEndpoints;

namespace Fms.Research.Endpoints;

internal static class StudentProjectEndpoints
{
    internal static void MapStudentProjects(this IEndpointRouteBuilder routes)
    {
        var api = routes.MapProposals<StudentProjectReader>("/api/v1/student-projects", ProposalSql.Projects);
        api.MapGet("/departments", (HttpContext http, OutputReader outputs, CancellationToken ct) =>
            ReadAsync(http, async scope => scope.SeesOthers ? Results.Ok(await outputs.ReadDepartmentsAsync(scope, ct)) : Forbidden()));
        api.MapGet("/students", (string? search, HttpContext http, NpgsqlDataSource database, CancellationToken ct) =>
            ReadAsync(http, async scope => !scope.CanRegister ? Forbidden() : QueryValues.TryReadSearch(search, out var text)
                ? Results.Ok(await StudentProjectReader.StudentsAsync(database, scope.FacultyId!.Value, text, ct)) : BadFilter()));
        api.MapGet("/{id:guid}/students", (Guid id, string? search, HttpContext http, NpgsqlDataSource database, CancellationToken ct) =>
            ReadAsync(http, async scope =>
            {
                if (!scope.CanRegister) return Forbidden();
                if (!QueryValues.TryReadSearch(search, out var text)) return BadFilter();
                return await StudentProjectReader.OwnFacultyAsync(database, scope, id, ct) is { } faculty
                    ? Results.Ok(await StudentProjectReader.StudentsAsync(database, faculty, text, ct)) : Answer(Refusal.Missing);
            }));

        api.MapPost("", (StudentProjectInput input, HttpContext http, StudentProjectChanges changes) =>
            WriteAsync(http, async request => Created(await changes.SaveAsync(request, null, input))));
        api.MapPut("/{id:guid}", (Guid id, StudentProjectInput input, HttpContext http, StudentProjectChanges changes) =>
            WriteAsync(http, async request => Answer((await changes.SaveAsync(request, id, input)).Refusal)));

        void MapUpload(string route, ProposalAction action)
        {
            api.MapPost(route, (Guid id, HttpContext http, StudentProjectChanges changes) =>
                WriteAsync(http, request => PdfUpload.WithFileAsync(http, async file =>
                {
                    var form = http.Request.Form;
                    return Answer((await changes.UploadAsync(request, id, action, file, VersionCheck.From(form["version"]), form["result"])).Refusal);
                }, request.Ct))).WithMetadata(new PdfUpload.AnySize());
        }

        MapUpload("/{id:guid}/report", ProposalAction.Report);
        MapUpload("/{id:guid}/result", ProposalAction.Result);
        api.MapPost("/{id:guid}/result-correction", (Guid id, HttpContext http, StudentProjectChanges changes) =>
            WriteAsync(http, request => PdfUpload.WithFileIfSentAsync(http, async file =>
            {
                var form = http.Request.Form;
                var input = new ReasonInput(form["reason"], VersionCheck.From(form["version"]).Read);
                return Answer((await changes.CorrectAsync(request, id, file, input, form["result"])).Refusal);
            }, request.Ct))).WithMetadata(new PdfUpload.AnySize());
        api.MapDownload("/{id:guid}/report", ProposalSql.Projects, "report_file_id");
        api.MapDownload("/{id:guid}/minutes", ProposalSql.Projects, "minutes_file_id");
        api.MapGet("/{id:guid}/corrections/{correction:guid}/minutes", (Guid id, Guid correction, HttpContext http, NpgsqlDataSource database,
            IFileStore files, CancellationToken ct) => ReadAsync(http, async scope =>
                await StudentProjectReader.ReplacedMinutesAsync(database, scope, id, correction, ct) is { } fileId
                    && await files.OpenAsync(fileId, ct) is { } file
                    ? await PdfUpload.SendAsync(http, file, "student_projects", id) : Answer(Refusal.Missing)));
    }
}
