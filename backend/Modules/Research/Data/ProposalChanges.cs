using System.Text.Json;
using System.Text.Json.Nodes;
using Fms.Files.Interfaces;
using Fms.Research.Models;
using Fms.Shared.Http;
using Fms.Shared.Infrastructure;
using Fms.Shared.Interfaces;
using Npgsql;

namespace Fms.Research.Data;

internal sealed record ProposalRequest(ResearchScope Scope, Actor Actor, CancellationToken Ct);
/// <summary>A reason goes to the history only.</summary>
internal sealed record ProposalSave(Guid? Id, Refusal? Refusal, string? Reason = null)
{
    internal static ProposalSave Deny(Refusal refusal) => new(null, refusal);
}

internal sealed class ProposalChanges(NpgsqlDataSource database, IAuditLog audit, INotificationSender notifications, IFileStore files)
{
    internal async Task<ProposalSave> RunAsync(ProposalRequest request, ProposalSql sql, Guid? id, ProposalAction action,
        VersionCheck version, UploadedFile? upload, Func<Change, DateOnly, Guid?, Task<ProposalSave>> save)
    {
        // Leave scope and refusal precedence (missing, forbidden, stale) to the locked checks below.
        var canUpload = action == ProposalAction.Report ? request.Scope.CanDeclare : request.Scope.IsSecretary;
        var hasVersion = id is null || version.Read.HasValue;
        await using var file = upload is not null && canUpload && hasVersion ? await files.PrepareAsync(upload, request.Ct) : null;
        await using var change = await Change.StartAsync(database, request.Actor, audit, notifications, request.Ct);
        Proposal? old = null;
        JsonElement? before = null;
        if (id is { } key)
        {
            await using var command = change.CreateCommand($"SELECT p.id FROM {sql.Table} p WHERE p.id=@id AND {sql.Visible} FOR UPDATE");
            ProposalSql.Add(command, request.Scope);
            command.Parameters.AddWithValue("id", key);
            if (await command.ExecuteScalarAsync(change.Ct) is null) return ProposalSave.Deny(Refusal.Missing);
            (old, before) = await SnapshotAsync(change, sql, key, request.Scope);
            if (old.Check(action, request.Scope, version) is { } refusal) return ProposalSave.Deny(refusal);
            if (action == ProposalAction.Edit && sql == ProposalSql.Conferences &&
                await CheckDeanAsync(change, sql, request.Scope) is { } dean) return ProposalSave.Deny(dean);
        }
        else if (await CheckStartAsync(change, sql, request.Scope) is { } refusal) return ProposalSave.Deny(refusal);

        try
        {
            if (file is not null) await file.AddRowAsync(change);
            var saved = await save(change, old?.Today ?? await VietnamDate.ReadAsync(change), file?.Id);
            if (saved.Id is not { } record) return saved;
            var (next, after) = await SnapshotAsync(change, sql, record, request.Scope);
            await RecordAsync(change, sql, next, action, before, WithReason(after, saved.Reason));
            await change.CommitAsync();
            file?.Keep();
            return saved;
        }
        catch (PostgresException problem) when (problem.SqlState == PostgresErrorCodes.UniqueViolation)
        {
            return ProposalSave.Deny(new(409, sql == ProposalSql.Projects
                ? "Khoa đã có đề tài cùng tên trong năm học này." : "Khoa đã có hội thảo cùng tên trong ngày này."));
        }
    }

    private static JsonElement WithReason(JsonElement after, string? reason)
    {
        if (reason is null) return after;
        var values = JsonObject.Create(after)!;
        values["correctionReason"] = reason;
        return JsonSerializer.SerializeToElement(values);
    }

    private static async Task<Refusal?> CheckStartAsync(Change change, ProposalSql sql, ResearchScope scope) =>
        (sql == ProposalSql.Projects ? scope.CanRegister : scope.IsSecretary) ? await CheckDeanAsync(change, sql, scope) : Refusal.NotAllowed;

    /// <summary>Nobody could approve what the Dean of the faculty writes, also under another role.</summary>
    private static async Task<Refusal?> CheckDeanAsync(Change change, ProposalSql sql, ResearchScope scope)
    {
        var deans = await change.FindPeopleAsync(Change.DeansInPerson, scope.FacultyId!.Value);
        if (!deans.Contains(change.ActorId)) return null;
        return new(403, $"{RoleLabels.DisplayName("Dean")} chưa {(sql == ProposalSql.Projects ? "đăng ký đề tài" : "lập kế hoạch hội thảo")} trên FMS được.");
    }

    private static async Task<(Proposal, JsonElement)> SnapshotAsync(Change change, ProposalSql sql, Guid id, ResearchScope scope)
    {
        var fields = sql == ProposalSql.Projects ? StudentProjectChanges.History : ConferenceChanges.History;
        await using var command = change.CreateCommand($"""
            {sql.Source}
            SELECT {ProposalSql.Facts},jsonb_build_object('state',p.state,'returnReason',p.return_reason,{fields})
            FROM proposals p WHERE p.id=@id
            """);
        ProposalSql.Add(command, scope);
        command.Parameters.AddWithValue("id", id);
        return (await Sql.ReadAllAsync(command, row => (ProposalSql.Read(row), row.GetFieldValue<JsonElement>(9)), change.Ct)).Single();
    }

    private static async Task RecordAsync(Change change, ProposalSql sql, Proposal next, ProposalAction action,
        JsonElement? before, JsonElement after)
    {
        var verb = action switch
        {
            ProposalAction.Endorse => "endorsed",
            ProposalAction.Approve => "approved",
            ProposalAction.Return => "returned",
            ProposalAction.Report => "submitted",
            ProposalAction.Result => "finished",
            ProposalAction.Correction => "corrected",
            ProposalAction.Proceedings => "proceedings_added",
            _ => before is null ? "created" : "edited",
        };
        var project = sql == ProposalSql.Projects;
        var kind = project ? "student_project." : "conference.";
        if (project) await change.RecordAsync(kind + verb, "student_projects", next.Id, before, after);
        else await change.RecordAsync(kind + verb, "conferences", next.Id, before, after);
        if (action == ProposalAction.Proceedings) return;

        IEnumerable<Guid> recipients = [next.Owner];
        if (action is ProposalAction.Edit or ProposalAction.Endorse or ProposalAction.Report)
        {
            var condition = next.State switch
            {
                "ENDORSING" => ProposalSql.ViceDeans + " AND faculty_id=@place",
                "SUBMITTED" => Change.SecretariesOfFaculty,
                _ => Change.DeansOfFaculty,
            };
            var people = await change.FindPeopleAsync(condition + " AND " + ProposalSql.Active, next.Faculty);
            recipients = people.Where(person => person != next.Owner && person != next.Editor);
            if (action != ProposalAction.Report) verb = "waiting";
        }
        if (project) await change.NotifyAsync(kind + verb, "student_projects", next.Id, recipients);
        else await change.NotifyAsync(kind + verb, "conferences", next.Id, recipients);
    }

    internal async Task<Refusal?> ReviewAsync(ProposalRequest request, ProposalSql sql, Guid id,
        ProposalAction action, VersionCheck version, ReasonInput? input = null)
    {
        var saved = await RunAsync(request, sql, id, action, version, null, async (change, _, _) =>
        {
            string? reason = null;
            if (input is not null && !input.TryRead(out reason)) return ProposalSave.Deny(new(400, ReasonInput.Problem));
            var update = action switch
            {
                ProposalAction.Return => "endorsed_by=NULL, endorsed_at=NULL, return_reason=@reason",
                ProposalAction.Endorse => "endorsed_by=@actor, endorsed_at=now()",
                _ => """
                    endorsed_by=coalesce(endorsed_by,@actor), endorsed_at=coalesce(endorsed_at,now()),
                    approved_by=@actor, approved_at=now(), status=@approved
                    """,
            };
            await using var command = change.CreateCommand($"UPDATE {sql.Table} SET {update},updated_at=clock_timestamp() WHERE id=@id");
            command.Parameters.AddWithValue("id", id);
            command.Parameters.AddWithValue("actor", change.ActorId);
            command.Parameters.AddWithValue("approved", sql.ApprovedStatus);
            Sql.AddText(command, "reason", reason);
            await command.ExecuteNonQueryAsync(change.Ct);
            return new(id, null);
        });
        return saved.Refusal;
    }
}
