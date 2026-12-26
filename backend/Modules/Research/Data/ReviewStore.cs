using Fms.Research.Models;
using Fms.Shared.Http;
using Fms.Shared.Infrastructure;
using Fms.Shared.Interfaces;

namespace Fms.Research.Data;

/// <summary>The two checks of UC-03: the Secretary looks at the evidence, then the Dean or the vice dean for research approves.</summary>
internal sealed class ReviewStore(OutputChanges changes)
{
    private const string Table = "research_outputs";
    private const string Approvers = $"(({Change.DeansOfFaculty}) OR (role='ViceDean' AND portfolio='research' AND faculty_id=@place))";

    internal Task<Refusal?> VerifyAsync(Guid id, VersionCheck version, ResearchScope scope, Actor actor, CancellationToken ct) =>
        changes.RunAsync(id, scope, actor, OutputRules.CheckVerify, async (change, output) =>
        {
            if (await changes.CheckYearAsync(change, output) is { } closed) return closed;
            await UpdateAsync(change, id, $"status='{OutputStatus.Verified}', verified_by=@person, verified_at=now(), review_note=NULL");
            await RecordAsync(change, "research.verified", output, OutputStatus.Verified, null);
            await change.NotifyAsync("research.verified", Table, id, await change.FindPeopleAsync(Approvers, output.Facts.FacultyId!.Value));
            return null;
        }, ct, version);

    internal Task<Refusal?> ApproveAsync(Guid id, VersionCheck version, ResearchScope scope, Actor actor, CancellationToken ct) =>
        changes.RunAsync(id, scope, actor, OutputRules.CheckApprove, async (change, output) =>
        {
            if (await changes.CheckYearAsync(change, output) is { } closed) return closed;
            await UpdateAsync(change, id, "approved_by=@person, approved_at=now()");
            await RecordAsync(change, "research.approved", output, OutputStatus.Approved, null);
            await NotifyAuthorsAsync(change, "research.approved", output);
            return null;
        }, ct, version);

    /// <summary>The output starts again at the first check after the lecturer corrected it.</summary>
    internal Task<Refusal?> ReturnAsync(Guid id, string reason, VersionCheck version, ResearchScope scope, Actor actor, CancellationToken ct) =>
        changes.RunAsync(id, scope, actor, OutputRules.CheckReturn, async (change, output) =>
        {
            // An output that was not approved counts for nothing, so it can still go back.
            if (output.Facts.Status == OutputStatus.Approved && await changes.CheckYearAsync(change, output) is { } closed) return closed;
            await UpdateAsync(change, id, $"""
                status='{OutputStatus.Rejected}', review_note=@reason, verified_by=NULL, verified_at=NULL, approved_by=NULL, approved_at=NULL
                """, reason);
            await RecordAsync(change, "research.returned", output, OutputStatus.Rejected, reason);
            await NotifyAuthorsAsync(change, "research.returned", output);
            return null;
        }, ct, version);

    private static async Task UpdateAsync(Change change, Guid id, string assignments, string? reason = null)
    {
        await using var command = change.CreateCommand($"UPDATE research_outputs SET {assignments} WHERE id=@id");
        command.Parameters.AddWithValue("id", id);
        command.Parameters.AddWithValue("person", change.ActorId);
        Sql.AddText(command, "reason", reason);
        await command.ExecuteNonQueryAsync(change.Ct);
    }

    private static Task RecordAsync(Change change, string action, LockedOutput output, string status, string? reason) =>
        change.RecordAsync(action, Table, output.Facts.Id, new { output.Facts.Status }, new { status, reason });

    private static Task NotifyAuthorsAsync(Change change, string kind, LockedOutput output) =>
        change.NotifyAsync(kind, Table, output.Facts.Id, output.Facts.Authors.Select(author => author.Id));
}
