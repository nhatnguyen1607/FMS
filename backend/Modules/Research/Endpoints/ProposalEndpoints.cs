using Fms.Files.Interfaces;
using Fms.Research.Data;
using Fms.Research.Models;
using Fms.Shared.Http;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Fms.Shared.Interfaces;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using static Fms.Shared.Http.ApiResponses;

namespace Fms.Research.Endpoints;

internal static class ProposalEndpoints
{
    internal static RouteGroupBuilder MapProposals<T>(this IEndpointRouteBuilder routes, string path, ProposalSql sql)
        where T : ProposalReader
    {
        // The route analyzer of ASP.NET Core crashes on a handler parameter of a generic type.
        static ProposalReader Reader(HttpContext http) => http.RequestServices.GetRequiredService<T>();

        var api = routes.MapGroup(path).RequireAuthorization();
        api.MapGet("", (HttpContext http, CancellationToken ct) =>
            ReadAsync(http, async scope => ProposalFilter.Read(http.Request.Query, sql == ProposalSql.Projects) is { } filter
                ? Results.Ok(await Reader(http).PageAsync(filter, scope, ct)) : BadFilter()));
        api.MapGet("/{id:guid}", (Guid id, HttpContext http, CancellationToken ct) =>
            ReadAsync(http, async scope => Detail(await Reader(http).DetailAsync(id, scope, ct))));

        void MapDecision(string route, ProposalAction action)
        {
            api.MapPost(route, (Guid id, VersionInput input, HttpContext http, ProposalChanges changes) =>
                WriteAsync(http, async request => Answer(await changes.ReviewAsync(request, sql, id, action, new(input.Version)))));
        }

        MapDecision("/{id:guid}/endorse", ProposalAction.Endorse);
        MapDecision("/{id:guid}/approve", ProposalAction.Approve);
        api.MapPost("/{id:guid}/return", (Guid id, ReasonInput input, HttpContext http, ProposalChanges changes) =>
            WriteAsync(http, async request => Answer(await changes.ReviewAsync(request, sql, id, ProposalAction.Return, new(input.Version), input))));
        return api;
    }

    internal static void MapDownload(this RouteGroupBuilder api, string route, ProposalSql sql, string column, bool plan = false)
    {
        api.MapGet(route, (Guid id, HttpContext http, NpgsqlDataSource database, IFileStore files, CancellationToken ct) =>
            ReadAsync(http, async scope =>
            {
                if (plan && !scope.SeesPlans) return Answer(Refusal.Missing);
                await using var command = database.CreateCommand($"SELECT p.{column} FROM {sql.Table} p WHERE p.id=@id AND {sql.Visible}");
                ProposalSql.Add(command, scope);
                command.Parameters.AddWithValue("id", id);
                if (await command.ExecuteScalarAsync(ct) is not Guid fileId || await files.OpenAsync(fileId, ct) is not { } file)
                    return Answer(Refusal.Missing);
                return await PdfUpload.SendAsync(http, file, sql.Table, id);
            }));
    }

    internal static Task<IResult> ReadAsync(HttpContext http, Func<ResearchScope, Task<IResult>> read)
    {
        http.Response.Headers.CacheControl = "no-store";
        return Scope(http) is { } scope ? read(scope) : Task.FromResult(Forbidden());
    }

    internal static Task<IResult> WriteAsync(HttpContext http, Func<ProposalRequest, Task<IResult>> write)
    {
        if (!IsAppRequest(http)) return Task.FromResult(MissingHeader());
        return Scope(http) is { } scope ? write(new(scope, GetActor(http), http.RequestAborted)) : Task.FromResult(Forbidden());
    }

    private static ResearchScope? Scope(HttpContext http)
    {
        var user = http.Features.Get<ICurrentUser>()!;
        return ResearchScope.For(user.Id, user.Active);
    }

    internal static IResult Created(ProposalSave result) => AnswerNew((result.Id, result.Refusal));
}
