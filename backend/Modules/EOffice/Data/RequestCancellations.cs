using Fms.EOffice.Models;
using Fms.Shared.Http;
using Fms.Shared.Infrastructure;
using Fms.Shared.Interfaces;
using static Fms.EOffice.Data.RequestChanges;

namespace Fms.EOffice.Data;

/// <summary>An approved request ends only when the faculty confirms what the author asks. Until then it holds.</summary>
internal sealed class RequestCancellations(RequestChanges changes, ClassChanges classes)
{
    internal Task<Refusal?> AskAsync(Guid id, VersionCheck version, ReasonInput input, RequestScope scope, Actor actor, CancellationToken ct) =>
        changes.RunAsync(id, version, scope, actor, RequestRules.Cancel, async (change, record) =>
        {
            if (!input.TryRead(out var reason)) return new(400, ReasonInput.Problem);
            await using var command = change.CreateCommand(
                "UPDATE requests SET cancel_requested_at=clock_timestamp(),cancel_reason=@reason WHERE id=@id");
            command.Parameters.AddWithValue("id", id);
            command.Parameters.AddWithValue("reason", reason!);
            await command.ExecuteNonQueryAsync(ct);
            await change.RecordAsync("request.cancel_requested", RequestChanges.Table, id, null, new { reason });
            await change.NotifyAsync("request.cancel_requested", RequestChanges.Table, id,
                await RequestWorkflow.RecipientsAsync(change, record.Facts, "Dean"));
            return null;
        }, ct);

    internal Task<Refusal?> ConfirmAsync(Guid id, VersionCheck version, RequestScope scope, Actor actor, CancellationToken ct) =>
        changes.RunAsync(id, version, scope, actor, RequestRules.SettleCancel(confirm: true), async (change, record) =>
        {
            var facts = record.Facts;
            if (facts.Kind == RequestKind.ClassChange && await classes.CheckReturnAsync(change, id) is { } clash) return clash;
            await SetStatusAsync(change, id, RequestStatus.Cancelled);
            await change.RecordAsync("request.cancelled", RequestChanges.Table, id, new { facts.Status },
                new { status = RequestStatus.Cancelled, byDelegation = scope.ActsForDean });
            var people = facts.Department is null ? [] : await RequestWorkflow.RecipientsAsync(change, facts, "DepartmentHead");
            await change.NotifyAsync("request.cancelled", RequestChanges.Table, id, [facts.Author, .. people]);
            return null;
        }, ct);

    internal Task<Refusal?> RefuseAsync(Guid id, VersionCheck version, ReasonInput input, RequestScope scope, Actor actor, CancellationToken ct) =>
        changes.RunAsync(id, version, scope, actor, RequestRules.SettleCancel(confirm: false), async (change, record) =>
        {
            if (!input.TryRead(out var reason)) return new(400, ReasonInput.Problem);
            await using var command = change.CreateCommand("UPDATE requests SET cancel_requested_at=NULL,cancel_reason=NULL WHERE id=@id");
            command.Parameters.AddWithValue("id", id);
            await command.ExecuteNonQueryAsync(ct);
            await change.RecordAsync("request.cancel_refused", RequestChanges.Table, id, null,
                new { reason, byDelegation = scope.ActsForDean });
            await change.NotifyAsync("request.cancel_refused", RequestChanges.Table, id, [record.Facts.Author]);
            return null;
        }, ct);
}
