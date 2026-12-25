using Fms.Shared.Http;
using Fms.Shared.Infrastructure;
using Fms.Shared.Interfaces;
using Fms.Syllabuses.Models;

namespace Fms.Syllabuses.Data;

/// <summary>The three steps of document 04: department head, vice dean for training, Dean.</summary>
internal sealed class ReviewStore(SyllabusChanges changes)
{
    private const string TrainingViceDeans = "role='ViceDean' AND portfolio='training' AND faculty_id=@place";

    internal Task<Refusal?> ApproveAsync(Guid id, VersionCheck version, SyllabusScope scope, Actor actor, CancellationToken ct) =>
        changes.RunAsync(id, version, scope, actor, SyllabusRules.CheckApprove, async (change, syllabus) =>
        {
            var next = SyllabusRules.NextStatus(syllabus);
            var isLast = next == SyllabusStatus.Approved;
            await using var command = change.CreateCommand(
                $"UPDATE syllabuses SET status=@next{(isLast ? ", approved_by=@person, approved_at=now()" : "")} WHERE id=@id");
            command.Parameters.AddWithValue("id", id);
            command.Parameters.AddWithValue("next", next);
            command.Parameters.AddWithValue("person", change.ActorId);
            await command.ExecuteNonQueryAsync(ct);
            await change.RecordAsync("syllabus.approved", SyllabusChanges.Table, id, new { status = syllabus.Status }, new { status = next });
            if (isLast) await change.NotifyAsync("syllabus.approved", SyllabusChanges.Table, id, [syllabus.WrittenBy]);
            else await change.NotifyAsync("syllabus.waiting", SyllabusChanges.Table, id, await change.FindPeopleAsync(
                next == SyllabusStatus.ViceDeanReview ? TrainingViceDeans : Change.DeansOfFaculty, syllabus.FacultyId));
            return null;
        }, ct);

    /// <summary>A returned version starts again at the department head after it was corrected.</summary>
    internal Task<Refusal?> ReturnAsync(Guid id, string reason, VersionCheck version, SyllabusScope scope, Actor actor, CancellationToken ct) =>
        changes.RunAsync(id, version, scope, actor, SyllabusRules.CheckReturn, async (change, syllabus) =>
        {
            await using var command = change.CreateCommand(
                $"UPDATE syllabuses SET status='{SyllabusStatus.Returned}', return_reason=@reason WHERE id=@id");
            command.Parameters.AddWithValue("id", id);
            command.Parameters.AddWithValue("reason", reason);
            await command.ExecuteNonQueryAsync(ct);
            await change.RecordAsync("syllabus.returned", SyllabusChanges.Table, id, new { status = syllabus.Status },
                new { status = SyllabusStatus.Returned, reason });
            await change.NotifyAsync("syllabus.returned", SyllabusChanges.Table, id, [syllabus.WrittenBy]);
            return null;
        }, ct);
}
