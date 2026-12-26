using System.Data;
using Fms.Advising.Models;
using Fms.Shared.Infrastructure;
using Npgsql;
using NpgsqlTypes;

namespace Fms.Advising.Data;

internal sealed class ClassReader(NpgsqlDataSource database, AdvisingPage pages)
{
    private const string DefaultSemester = $"t.starts_on <= {VietnamDate.Today}";
    private const string Joins = $"""
        FROM student_classes c JOIN faculties f ON f.id=c.faculty_id
        {AdvisingScope.CurrentAdviser}
        """;
    private const string Source = $"{Joins} WHERE {AdvisingScope.Classes}";
    private const string Filtered = """
        AND (@filter_faculty IS NULL OR c.faculty_id=@filter_faculty)
        AND (@search IS NULL OR c.code ILIKE @search OR adviser.full_name ILIKE @search)
        """;
    private const string AdviserFilter = "(@without IS NULL OR (a.id IS NULL)=@without)";
    private const string Overview = $"""
        SELECT c.id, c.code, c.cohort, f.id, f.name, adviser.id, adviser.full_name,
            (SELECT name FROM departments WHERE id=adviser.department_id),
            tally.total,
            (SELECT count(*) FROM advising_entries e JOIN semesters t ON t.id=@semester
                WHERE e.class_id=c.id AND e.kind='CLASS_MEETING' AND e.held_on BETWEEN t.starts_on AND t.ends_on),
            warnings.id, warnings.code, tally.warned, tally.counselled
        {WithWarnings}
        """;
    private const string WithWarnings = $"""
        {Joins}
        LEFT JOIN LATERAL (
            SELECT available.id, available.code
            FROM semesters chosen JOIN semesters available
                ON (available.starts_on, available.code) <= (chosen.starts_on, chosen.code)
            WHERE @can_see AND chosen.id=@semester AND EXISTS (
                SELECT 1 FROM student_semesters ss JOIN students s ON s.id=ss.student_id
                WHERE ss.semester_id=available.id AND s.faculty_id=c.faculty_id)
            ORDER BY available.starts_on DESC, available.code DESC LIMIT 1
        ) warnings ON true
        LEFT JOIN LATERAL (
            SELECT count(*) AS total, count(*) FILTER (WHERE ss.warning_level>0) AS warned,
                count(*) FILTER (WHERE EXISTS (
                    SELECT 1 FROM advising_entries e JOIN semesters t ON t.id=@semester
                    WHERE e.class_id=c.id AND e.student_id=s.id AND e.kind='COUNSELLING'
                        AND e.held_on BETWEEN t.starts_on AND t.ends_on
                )) AS counselled
            FROM students s LEFT JOIN student_semesters ss ON ss.student_id=s.id AND ss.semester_id=warnings.id
            WHERE s.class_id=c.id AND {AdvisingScope.Studying}
        ) tally ON true
        WHERE {AdvisingScope.Classes}
        """;

    internal Task<object?> ListAsync(AdvisingScope scope, ClassFilter filter, CancellationToken ct) =>
        pages.ReadAsync(scope, filter.Semester, DefaultSemester, filter, $"""
            SELECT count(*) FILTER (WHERE {AdviserFilter} AND (NOT @warned OR tally.warned>0)),
                count(a.id), count(*) FILTER (WHERE a.id IS NULL),
                CASE WHEN @can_see THEN coalesce(sum(tally.warned),0)::bigint END,
                CASE WHEN @can_see THEN count(*) FILTER (WHERE tally.warned>0) END
            {WithWarnings} {Filtered}
            """, $"""
            {Overview} {Filtered} AND {AdviserFilter} AND (NOT @warned OR tally.warned>0)
            ORDER BY CASE WHEN @warned THEN tally.warned END DESC,c.code LIMIT @size OFFSET @offset
            """, cmd =>
        {
            Sql.AddId(cmd, "filter_faculty", filter.Faculty);
            cmd.Parameters.AddWithValue("warned", filter.Warned);
            cmd.Parameters.AddWithValue("without", NpgsqlDbType.Boolean, (object?)filter.WithoutAdviser ?? DBNull.Value);
            cmd.Parameters.AddWithValue("can_see", AdvisingRules.Warnings(scope));
        }, r => new
        {
            withAdviser = r.GetInt64(1), withoutAdviser = r.GetInt64(2),
            warned = Sql.ReadValue<long>(r, 3), warnedClasses = Sql.ReadValue<long>(r, 4)
        },
            r => Read(r, scope), ct);

    internal async Task<object?> DetailAsync(AdvisingScope scope, Guid id, Guid? requested, CancellationToken ct)
    {
        await using var connection = await database.OpenConnectionAsync(ct);
        await using var transaction = await connection.BeginTransactionAsync(IsolationLevel.RepeatableRead, ct);
        var semester = await AdvisingPage.FindSemesterAsync(connection, transaction, scope, requested, DefaultSemester, ct);
        if (requested is not null && semester is null) return null;
        await using var command = new NpgsqlCommand($"{Overview} AND c.id=@id", connection, transaction);
        scope.Add(command);
        command.Parameters.AddWithValue("id", id);
        command.Parameters.AddWithValue("can_see", AdvisingRules.Warnings(scope));
        Sql.AddId(command, "semester", semester?.Id);
        if ((await Sql.ReadAllAsync(command, r => Read(r, scope), ct)).SingleOrDefault() is not { } item) return null;
        await using var history = new NpgsqlCommand("""
            SELECT u.id, u.full_name, a.starts_on, a.ends_on FROM class_advisers a
            JOIN users u ON u.id=a.lecturer_id WHERE a.class_id=@id ORDER BY a.starts_on DESC
            """, connection, transaction);
        history.Parameters.AddWithValue("id", id);
        var advisers = await Sql.ReadAllAsync(history, r => new
        {
            id = r.GetGuid(0), name = r.GetString(1), startsOn = r.GetFieldValue<DateOnly>(2), endsOn = Sql.ReadValue<DateOnly>(r, 3)
        }, ct);
        return new
        {
            item.Id, item.Code, item.Cohort, item.Faculty, item.Adviser, item.StudentCount, item.Meetings, item.Warnings,
            item.WarningsMissing, item.Counselled, semester, advisers,
            actions = new { canWrite = AdvisingRules.CanWrite(scope, item.Adviser?.Id), canSeeResults = AdvisingRules.Results(scope) }
        };
    }

    internal async Task<List<ClassName>> OptionsAsync(AdvisingScope scope, CancellationToken ct)
    {
        await using var command = database.CreateCommand($"SELECT c.id, c.code {Source} ORDER BY c.code");
        scope.Add(command);
        return await Sql.ReadAllAsync(command, r => new ClassName(r.GetGuid(0), r.GetString(1)), ct);
    }

    internal async Task<List<StudentName>?> StudentsAsync(AdvisingScope scope, Guid id, string? search, CancellationToken ct)
    {
        await using var command = database.CreateCommand($"""
            SELECT s.id, s.student_code, s.full_name
            FROM student_classes c {AdvisingScope.CurrentAdviser}
            LEFT JOIN students s ON s.class_id=c.id AND {AdvisingScope.Studying}
                AND (@search IS NULL OR s.student_code ILIKE @search OR s.full_name ILIKE @search)
            WHERE c.id=@id AND {AdvisingScope.Classes}
            ORDER BY s.student_code LIMIT 20
            """);
        scope.Add(command);
        command.Parameters.AddWithValue("id", id);
        Sql.AddSearch(command, search);
        var rows = await Sql.ReadAllAsync(command,
            r => r.IsDBNull(0) ? null : new StudentName(r.GetGuid(0), r.GetString(1), r.GetString(2)), ct);
        return rows.Count == 0 ? null : [.. rows.OfType<StudentName>()];
    }

    private sealed record Adviser(Guid Id, string Name, string? Department);
    private sealed record WarningSummary(Semester Semester, long Warned);
    private sealed record OverviewItem(Guid Id, string Code, short Cohort, NamedItem Faculty, Adviser? Adviser,
        long StudentCount, long Meetings, WarningSummary? Warnings, bool WarningsMissing, long Counselled);

    private static OverviewItem Read(NpgsqlDataReader r, AdvisingScope scope) => new(
        r.GetGuid(0), r.GetString(1), r.GetInt16(2), new(r.GetGuid(3), r.GetString(4)),
        r.IsDBNull(5) ? null : new(r.GetGuid(5), r.GetString(6), Sql.ReadText(r, 7)), r.GetInt64(8), r.GetInt64(9),
        r.IsDBNull(10) ? null : new(new(r.GetGuid(10), r.GetString(11)), r.GetInt64(12)),
        r.IsDBNull(10) && AdvisingRules.Warnings(scope), r.GetInt64(13));
}
