using Fms.Shared.Interfaces;
using Fms.Theses.Models;
using Npgsql;

namespace Fms.Theses.Data;

/// <summary>A thesis that the current change has locked, together with its council.</summary>
internal sealed record LockedThesis(ThesisFacts Facts, Guid FacultyId, Guid SemesterId, short AcademicYear, DateTimeOffset Version,
    string TitleVi, string TitleEn, decimal? PlagiarismRate, Scores Scores);

/// <summary>Runs changes to one thesis. Every change starts with the same lock and the rule that allows it.</summary>
internal sealed class ThesisChanges(NpgsqlDataSource database, IAuditLog audit, INotificationSender notifications)
{
    internal Task<Change> StartAsync(Actor actor, CancellationToken ct) => Change.StartAsync(database, actor, audit, notifications, ct);

    /// <summary>With a version, the change is refused when somebody else saved the thesis after that version was read.</summary>
    internal async Task<Refusal?> RunAsync(Guid thesisId, ThesisScope scope, Actor actor, Func<ThesisScope, ThesisFacts, Refusal?> check,
        Func<Change, LockedThesis, Task<Refusal?>> save, CancellationToken ct, VersionCheck? version = null)
    {
        await using var change = await StartAsync(actor, ct);
        if (await LockAsync(change, thesisId, scope) is not { } thesis) return Refusal.MissingThesis;
        if (check(scope, thesis.Facts) is { } refusal) return refusal;
        if (version is not null && version.Read != thesis.Version) return Refusal.Outdated;
        if (await save(change, thesis) is { } problem) return problem;
        await TouchAsync(change, thesisId);
        await change.CommitAsync();
        return null;
    }

    /// <summary>
    /// Locks the council before the thesis, like every change to a council does. Returns null when the thesis is not in the scope.
    /// </summary>
    private static async Task<LockedThesis?> LockAsync(Change change, Guid thesisId, ThesisScope scope)
    {
        await using (var council = change.CreateCommand(
            "SELECT id FROM thesis_councils WHERE id=(SELECT council_id FROM theses WHERE id=@id) FOR UPDATE"))
        {
            council.Parameters.AddWithValue("id", thesisId);
            await council.ExecuteNonQueryAsync(change.Ct);
        }
        await using (var row = change.CreateCommand("SELECT id FROM theses WHERE id=@id FOR UPDATE"))
        {
            row.Parameters.AddWithValue("id", thesisId);
            await row.ExecuteNonQueryAsync(change.Ct);
        }

        await using var command = change.CreateCommand($"""
            SELECT t.id,t.status,(SELECT count(m.completed_at)::int FROM thesis_milestones m WHERE m.thesis_id=t.id),t.department_id,
                t.supervisor_id,t.reviewer_id,t.council_id,c.status,
                (SELECT lecturer_id FROM thesis_council_members WHERE council_id=c.id AND role='{CouncilRole.Secretary}'),
                {ThesesSql.HasScores},d.faculty_id,t.semester_id,sem.academic_year,t.updated_at,t.title_vi,t.title_en,t.plagiarism_rate,
                t.supervisor_score,t.reviewer_score,t.council_score,t.final_score
            FROM theses t JOIN departments d ON d.id=t.department_id JOIN semesters sem ON sem.id=t.semester_id
            LEFT JOIN thesis_councils c ON c.id=t.council_id
            WHERE t.id=@id AND {ThesesSql.ThesisInScope}
            """);
        command.Parameters.AddWithValue("id", thesisId);
        ThesesSql.AddScope(command, scope);
        return (await ThesesSql.ReadAllAsync(command, ReadThesis, change.Ct)).SingleOrDefault();
    }

    private static LockedThesis ReadThesis(NpgsqlDataReader reader) => new(ReadFacts(reader, 0), reader.GetGuid(10), reader.GetGuid(11),
        reader.GetInt16(12), reader.GetFieldValue<DateTimeOffset>(13), reader.GetString(14), reader.GetString(15),
        ThesesSql.ReadValue<decimal>(reader, 16), ReadScores(reader, 17));

    /// <summary>Reads ten columns in the order of the record.</summary>
    internal static ThesisFacts ReadFacts(NpgsqlDataReader reader, int first) => new(reader.GetGuid(first), reader.GetString(first + 1),
        reader.GetInt32(first + 2), reader.GetGuid(first + 3), reader.GetGuid(first + 4), ThesesSql.ReadValue<Guid>(reader, first + 5),
        ThesesSql.ReadValue<Guid>(reader, first + 6), ThesesSql.ReadText(reader, first + 7), ThesesSql.ReadValue<Guid>(reader, first + 8),
        reader.GetBoolean(first + 9));

    internal static Scores ReadScores(NpgsqlDataReader reader, int first) => new(ThesesSql.ReadValue<decimal>(reader, first),
        ThesesSql.ReadValue<decimal>(reader, first + 1), ThesesSql.ReadValue<decimal>(reader, first + 2),
        ThesesSql.ReadValue<decimal>(reader, first + 3));

    /// <summary>A change of a milestone also counts as a change of the thesis, so the next person sees that the page is old.</summary>
    private static async Task TouchAsync(Change change, Guid thesisId)
    {
        await using var command = change.CreateCommand("UPDATE theses SET updated_at = clock_timestamp() WHERE id=@id");
        command.Parameters.AddWithValue("id", thesisId);
        await command.ExecuteNonQueryAsync(change.Ct);
    }
}

/// <summary>The version of the record that the person had on screen. Null when the request did not send one.</summary>
internal sealed record VersionCheck(DateTimeOffset? Read);
