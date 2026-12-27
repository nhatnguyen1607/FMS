using Fms.Lecturers.Interfaces;
using Fms.Shared.Http;
using Fms.Shared.Infrastructure;
using Fms.Shared.Interfaces;
using Fms.Theses.Models;
using Npgsql;

namespace Fms.Theses.Data;

/// <summary>A thesis that the current change has locked, together with its council.</summary>
internal sealed record LockedThesis(ThesisFacts Facts, Guid FacultyId, Guid SemesterId, short AcademicYear, DateTimeOffset Version,
    string TitleVi, string TitleEn, decimal? PlagiarismRate, Scores Scores);

/// <summary>Runs changes to one thesis. Every change starts with the same lock and the rule that allows it.</summary>
internal sealed class ThesisChanges(NpgsqlDataSource database, IClosedYears closedYears, IAuditLog audit,
    INotificationSender notifications)
{
    internal static readonly Refusal ClosedYear = new(409, IClosedYears.Problem);

    internal Task<Change> StartAsync(Actor actor, CancellationToken ct) => Change.StartAsync(database, actor, audit, notifications, ct);

    /// <summary>The change is refused when somebody else saved the thesis after that version was read.</summary>
    internal async Task<Refusal?> RunAsync(Guid thesisId, ThesisScope scope, Actor actor, Func<ThesisScope, ThesisFacts, Refusal?> check,
        Func<Change, LockedThesis, Task<Refusal?>> save, CancellationToken ct, VersionCheck version, Func<ThesisFacts, bool>? unchanged = null)
    {
        await using var change = await StartAsync(actor, ct);
        var isClosed = await IsYearClosedAsync(change, thesisId);
        if (await LockAsync(change, thesisId, scope) is not { } thesis) return Missing.Thesis;
        if (check(scope, thesis.Facts) is { } refusal) return refusal;
        if (isClosed) return ClosedYear;
        if (version.Check(thesis.Version) is { } outdated) return outdated;
        if (unchanged?.Invoke(thesis.Facts) == true) return null;
        if (await save(change, thesis) is { } problem) return problem;
        await TouchAsync(change, thesisId);
        await change.CommitAsync();
        return null;
    }

    /// <summary>Comes before the lock of the thesis, because approving new numbers grades theses.</summary>
    private async Task<bool> IsYearClosedAsync(Change change, Guid thesisId)
    {
        await using var command = change.CreateCommand("""
            SELECT sem.academic_year,d.faculty_id,t.supervisor_id FROM theses t JOIN departments d ON d.id=t.department_id
            JOIN semesters sem ON sem.id=t.semester_id WHERE t.id=@id
            """);
        command.Parameters.AddWithValue("id", thesisId);
        var found = await Sql.ReadAllAsync(command, reader => (Year: reader.GetInt16(0), Faculty: reader.GetGuid(1), Supervisor: reader.GetGuid(2)), change.Ct);
        return found.Count > 0 && await IsYearClosedAsync(change, found[0].Year, found[0].Faculty, found[0].Supervisor);
    }

    internal Task<bool> IsYearClosedAsync(Change change, short academicYear, Guid facultyId, params Guid[] supervisorIds) =>
        closedYears.IsClosedAsync(change.Connection, change.Transaction, academicYear, facultyId, supervisorIds, change.Ct);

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
                {ThesesSql.HasScores},t.final_score IS NOT NULL,d.faculty_id,t.semester_id,sem.academic_year,t.updated_at,t.title_vi,t.title_en,t.plagiarism_rate,
                t.supervisor_score,t.reviewer_score,t.council_score,t.final_score
            FROM theses t JOIN departments d ON d.id=t.department_id JOIN semesters sem ON sem.id=t.semester_id
            LEFT JOIN thesis_councils c ON c.id=t.council_id
            WHERE t.id=@id AND {ThesesSql.ThesisInScope}
            """);
        command.Parameters.AddWithValue("id", thesisId);
        ThesesSql.AddScope(command, scope);
        return (await Sql.ReadAllAsync(command, ReadThesis, change.Ct)).SingleOrDefault();
    }

    private static LockedThesis ReadThesis(NpgsqlDataReader reader) => new(ReadFacts(reader, 0), reader.GetGuid(11), reader.GetGuid(12),
        reader.GetInt16(13), reader.GetFieldValue<DateTimeOffset>(14), reader.GetString(15), reader.GetString(16),
        Sql.ReadValue<decimal>(reader, 17), ReadScores(reader, 18));

    /// <summary>Reads eleven columns in the order of the record.</summary>
    internal static ThesisFacts ReadFacts(NpgsqlDataReader reader, int first) => new(reader.GetGuid(first), reader.GetString(first + 1),
        reader.GetInt32(first + 2), reader.GetGuid(first + 3), reader.GetGuid(first + 4), Sql.ReadValue<Guid>(reader, first + 5),
        Sql.ReadValue<Guid>(reader, first + 6), Sql.ReadText(reader, first + 7), Sql.ReadValue<Guid>(reader, first + 8),
        reader.GetBoolean(first + 9), reader.GetBoolean(first + 10));

    internal static Scores ReadScores(NpgsqlDataReader reader, int first) => new(Sql.ReadValue<decimal>(reader, first),
        Sql.ReadValue<decimal>(reader, first + 1), Sql.ReadValue<decimal>(reader, first + 2),
        Sql.ReadValue<decimal>(reader, first + 3));

    /// <summary>A change of a milestone also counts as a change of the thesis, so the next person sees that the page is old.</summary>
    private static async Task TouchAsync(Change change, Guid thesisId)
    {
        await using var command = change.CreateCommand("UPDATE theses SET updated_at = clock_timestamp() WHERE id=@id");
        command.Parameters.AddWithValue("id", thesisId);
        await command.ExecuteNonQueryAsync(change.Ct);
    }
}
