using Fms.EOffice.Models;
using Fms.Shared.Http;
using Fms.Shared.Infrastructure;
using Fms.Shared.Interfaces;
using NpgsqlTypes;
using static Fms.EOffice.Data.RequestChanges;

namespace Fms.EOffice.Data;

internal sealed class RequestDecisions(RequestChanges changes, ClassChanges classes)
{
    internal Task<Refusal?> DecideAsync(Guid id, VersionCheck version, ReasonInput? rejection, RequestScope scope, Actor actor,
        CancellationToken ct) =>
        changes.RunAsync(id, version, scope, actor, RequestRules.Decision, async (change, record) =>
        {
            string? reason = null;
            if (rejection is not null && !rejection.TryRead(out reason)) return new(400, ReasonInput.Problem);
            var facts = record.Facts;
            if (rejection is null && facts.Kind == RequestKind.ClassChange && await classes.CheckAgainAsync(change, id) is { } clash) return clash;
            var step = facts.Current!;
            var result = rejection is null ? "APPROVED" : "REJECTED";
            var inPlace = step.Role == "DepartmentHead" && scope.Role != "DepartmentHead";
            // The Dean who approves in place of the head has said yes to both steps and is not asked again.
            await using var decide = change.CreateCommand("""
                UPDATE request_steps SET received_at=coalesce(received_at,moment.at),decided_by=@person,decided_at=moment.at,decided_ip=@ip,
                    result=@result,reason=@reason,updated_at=moment.at,in_place=@inPlace AND step_no=@step
                FROM (SELECT clock_timestamp() AS at) moment
                WHERE request_id=@id AND (step_no=@step OR (@inPlace AND @result='APPROVED' AND step_no>@step))
                """);
            decide.Parameters.AddWithValue("inPlace", inPlace);
            decide.Parameters.AddWithValue("person", scope.Person);
            decide.Parameters.AddWithValue("ip", NpgsqlDbType.Inet, (object?)actor.IpAddress ?? DBNull.Value);
            decide.Parameters.AddWithValue("result", result);
            decide.Parameters.AddWithValue("id", id);
            decide.Parameters.AddWithValue("step", step.StepNo);
            Sql.AddText(decide, "reason", reason);
            await decide.ExecuteNonQueryAsync(ct);

            var forwarded = result == "APPROVED" && step.Role == "DepartmentHead" && !inPlace;
            var status = forwarded ? RequestStatus.Pending : result;
            await SetStatusAsync(change, id, status);
            await change.RecordAsync(rejection is null ? "request.approved" : "request.rejected", RequestChanges.Table, id,
                new { facts.Status },
                new { step.StepNo, step.Role, status, byDelegation = scope.ActsForDean && (inPlace || step.Role == "Dean"), inPlace, reason });
            if (inPlace)
                await change.NotifyAsync("request.decided_in_place", RequestChanges.Table, id,
                    await RequestWorkflow.RecipientsAsync(change, facts, "DepartmentHead"));

            if (forwarded)
            {
                await using var next = change.CreateCommand("""
                    UPDATE request_steps SET received_at=clock_timestamp(),updated_at=clock_timestamp() WHERE request_id=@id AND step_no=2
                    """);
                next.Parameters.AddWithValue("id", id);
                await next.ExecuteNonQueryAsync(ct);
                await change.NotifyAsync("request.waiting", RequestChanges.Table, id, await RequestWorkflow.RecipientsAsync(change, facts, "Dean"));
                await change.NotifyAsync("request.forwarded", RequestChanges.Table, id, [facts.Author]);
            }
            else if (rejection is not null)
            {
                await using var previous = change.CreateCommand("""
                    SELECT decided_by FROM request_steps WHERE request_id=@id AND step_no<@step AND result='APPROVED'
                    """);
                previous.Parameters.AddWithValue("id", id);
                previous.Parameters.AddWithValue("step", step.StepNo);
                var recipients = await Sql.ReadAllAsync(previous, row => row.GetGuid(0), ct);
                await change.NotifyAsync("request.rejected", RequestChanges.Table, id, [facts.Author, .. recipients]);
            }
            else
            {
                await change.NotifyAsync("request.approved", RequestChanges.Table, id, [facts.Author]);
            }
            return null;
        }, ct);
}
