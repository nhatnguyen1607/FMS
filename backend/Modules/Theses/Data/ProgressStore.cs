using Fms.Files.Interfaces;
using Fms.Shared.Http;
using Fms.Shared.Infrastructure;
using Fms.Shared.Interfaces;
using Fms.Theses.Models;
using Npgsql;

namespace Fms.Theses.Data;

internal sealed record ScoreContent(decimal Supervisor, decimal Reviewer, decimal Council);

/// <summary>Moves a thesis through its four milestones, or ends it as failed.</summary>
internal sealed class ProgressStore(ThesisChanges changes, IFileStore files, NpgsqlDataSource database)
{
    internal Task<Refusal?> ApproveOutlineAsync(Guid thesisId, ThesisScope scope, Actor actor, CancellationToken ct) =>
        changes.RunAsync(thesisId, scope, actor, ThesisRules.CheckOutline, async (change, _) =>
        {
            await CompleteAsync(change, thesisId, Step.Outline);
            await change.RecordAsync("thesis.outline_approved", "theses", thesisId, null, new { step = Step.Outline });
            return null;
        }, ct);

    /// <summary>A new draft replaces the one before and has to be checked again. The old file stays on the server.</summary>
    internal async Task<Refusal?> SubmitDraftAsync(Guid thesisId, UploadedFile draft, ThesisScope scope, Actor actor, CancellationToken ct)
    {
        NewFile? file = null;
        try
        {
            var refusal = await changes.RunAsync(thesisId, scope, actor, ThesisRules.CheckDraft, async (change, thesis) =>
            {
                file = await files.SaveAsync(change.Connection, change.Transaction, draft, change.ActorId, ct);
                var oldFile = await ReplaceDraftAsync(change, thesisId, file.Id);
                await SaveRateAsync(change, thesisId, null);
                await change.RecordAsync("thesis.draft_submitted", "theses", thesisId,
                    new { fileId = oldFile, thesis.PlagiarismRate }, new { fileId = file.Id });
                await change.NotifyAsync("thesis.draft_submitted", "theses", thesisId,
                    await change.FindPeopleAsync(Change.SecretariesOfFaculty, thesis.FacultyId));
                return null;
            }, ct);
            if (refusal is null) file!.Keep();
            return refusal;
        }
        catch (FileRefusedException problem)
        {
            return new(400, problem.Message);
        }
        finally
        {
            file?.Dispose();
        }
    }

    /// <summary>Returns null when the thesis is not in the scope or has no draft.</summary>
    internal async Task<StoredFile?> OpenDraftAsync(Guid thesisId, ThesisScope scope, CancellationToken ct)
    {
        await using var command = database.CreateCommand($"""
            SELECT m.file_id FROM theses t JOIN departments d ON d.id=t.department_id
            JOIN thesis_milestones m ON m.thesis_id=t.id AND m.step=@step WHERE t.id=@id AND {ThesesSql.ThesisInScope}
            """);
        command.Parameters.AddWithValue("id", thesisId);
        command.Parameters.AddWithValue("step", Step.Draft);
        ThesesSql.AddScope(command, scope);
        return await command.ExecuteScalarAsync(ct) is Guid fileId ? await files.OpenAsync(fileId, ct) : null;
    }

    /// <summary>A rate above the limit is not a fail: the supervisor submits a corrected draft and the rate is entered again.</summary>
    internal Task<Refusal?> SavePlagiarismAsync(Guid thesisId, decimal rate, VersionCheck version, ThesisScope scope, Actor actor,
        CancellationToken ct) =>
        changes.RunAsync(thesisId, scope, actor, ThesisRules.CheckPlagiarism, async (change, thesis) =>
        {
            await SaveRateAsync(change, thesisId, rate);
            var passes = rate <= ThesisRules.HighestPlagiarismRate;
            await (passes ? CompleteAsync(change, thesisId, Step.Plagiarism) : ReturnAsync(change, thesisId, Step.Plagiarism));
            await change.RecordAsync("thesis.plagiarism_checked", "theses", thesisId, new { thesis.PlagiarismRate },
                new { plagiarismRate = rate, passes });
            if (!passes) await change.NotifyAsync("thesis.plagiarism_too_high", "theses", thesisId, [thesis.Facts.SupervisorId]);
            return null;
        }, ct, version);

    /// <summary>The final score needs weights that the school has not given, so it stays empty and the thesis stays open.</summary>
    internal Task<Refusal?> SaveScoresAsync(Guid thesisId, ScoreContent scores, VersionCheck version, ThesisScope scope, Actor actor,
        CancellationToken ct) =>
        changes.RunAsync(thesisId, scope, actor, ThesisRules.CheckScores, async (change, thesis) =>
        {
            await using var command = change.CreateCommand(
                "UPDATE theses SET supervisor_score=@supervisor, reviewer_score=@reviewer, council_score=@council WHERE id=@id");
            command.Parameters.AddWithValue("id", thesisId);
            command.Parameters.AddWithValue("supervisor", scores.Supervisor);
            command.Parameters.AddWithValue("reviewer", scores.Reviewer);
            command.Parameters.AddWithValue("council", scores.Council);
            await command.ExecuteNonQueryAsync(ct);
            await CompleteAsync(change, thesisId, Step.Defence);
            await change.RecordAsync("thesis.scored", "theses", thesisId, thesis.Facts.HasScores ? thesis.Scores : null, scores);
            await change.NotifyAsync("thesis.scored", "theses", thesisId, [thesis.Facts.SupervisorId]);
            return null;
        }, ct, version);

    /// <summary>The reason is kept at the milestone where the thesis stopped.</summary>
    internal Task<Refusal?> FailAsync(Guid thesisId, string reason, ThesisScope scope, Actor actor, CancellationToken ct) =>
        changes.RunAsync(thesisId, scope, actor, ThesisRules.CheckFail, async (change, thesis) =>
        {
            var step = (short)Math.Min(thesis.Facts.CompletedSteps + 1, Step.Defence);
            await using var command = change.CreateCommand($"""
                WITH failed AS (UPDATE theses SET status='{ThesisStatus.Failed}' WHERE id=@id)
                UPDATE thesis_milestones SET note=@reason, updated_at = now() WHERE thesis_id=@id AND step=@step
                """);
            command.Parameters.AddWithValue("id", thesisId);
            command.Parameters.AddWithValue("reason", reason);
            command.Parameters.AddWithValue("step", step);
            await command.ExecuteNonQueryAsync(ct);
            await change.RecordAsync("thesis.failed", "theses", thesisId, new { thesis.Facts.Status },
                new { status = ThesisStatus.Failed, step, reason });
            await change.NotifyAsync("thesis.failed", "theses", thesisId, [thesis.Facts.SupervisorId]);
            return null;
        }, ct);

    /// <summary>A milestone that was completed before keeps its first time and person.</summary>
    private static async Task CompleteAsync(Change change, Guid thesisId, short step)
    {
        await using var command = change.CreateCommand("""
            UPDATE thesis_milestones SET completed_at = now(), completed_by=@person, updated_at = now()
            WHERE thesis_id=@id AND step=@step AND completed_at IS NULL
            """);
        command.Parameters.AddWithValue("id", thesisId);
        command.Parameters.AddWithValue("step", step);
        command.Parameters.AddWithValue("person", change.ActorId);
        await command.ExecuteNonQueryAsync(change.Ct);
    }

    private static async Task ReturnAsync(Change change, Guid thesisId, short step)
    {
        await using var command = change.CreateCommand(
            "UPDATE thesis_milestones SET completed_at=NULL, completed_by=NULL, updated_at = now() WHERE thesis_id=@id AND step=@step");
        command.Parameters.AddWithValue("id", thesisId);
        command.Parameters.AddWithValue("step", step);
        await command.ExecuteNonQueryAsync(change.Ct);
    }

    private static async Task<Guid?> ReplaceDraftAsync(Change change, Guid thesisId, Guid fileId)
    {
        await using var find = change.CreateCommand("SELECT file_id FROM thesis_milestones WHERE thesis_id=@id AND step=@step");
        find.Parameters.AddWithValue("id", thesisId);
        find.Parameters.AddWithValue("step", Step.Draft);
        var old = await find.ExecuteScalarAsync(change.Ct) as Guid?;

        await using var command = change.CreateCommand("""
            UPDATE thesis_milestones SET file_id=@file, completed_at = now(), completed_by=@person, updated_at = now()
            WHERE thesis_id=@id AND step=@step
            """);
        command.Parameters.AddWithValue("id", thesisId);
        command.Parameters.AddWithValue("step", Step.Draft);
        command.Parameters.AddWithValue("file", fileId);
        command.Parameters.AddWithValue("person", change.ActorId);
        await command.ExecuteNonQueryAsync(change.Ct);
        return old;
    }

    private static async Task SaveRateAsync(Change change, Guid thesisId, decimal? rate)
    {
        await using var command = change.CreateCommand("UPDATE theses SET plagiarism_rate=@rate WHERE id=@id");
        command.Parameters.AddWithValue("id", thesisId);
        command.Parameters.AddWithValue("rate", NpgsqlTypes.NpgsqlDbType.Numeric, (object?)rate ?? DBNull.Value);
        await command.ExecuteNonQueryAsync(change.Ct);
    }
}
