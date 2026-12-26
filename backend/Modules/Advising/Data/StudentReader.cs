using System.Data;
using Fms.Advising.Models;
using Fms.Shared.Infrastructure;
using Npgsql;

namespace Fms.Advising.Data;

internal sealed class StudentReader(NpgsqlDataSource database, AdvisingPage pages)
{
    private const string SemesterScope = $"""
        EXISTS (SELECT 1 {AdvisingScope.StudentSource} WHERE {AdvisingScope.Students}
            AND (EXISTS (SELECT 1 FROM student_semesters ss WHERE ss.student_id=s.id AND ss.semester_id=t.id)
                OR EXISTS (SELECT 1 FROM course_results cr WHERE cr.student_id=s.id AND cr.semester_id=t.id)))
        """;
    private const string Filtered = $"""
        {AdvisingScope.StudentSource}
        LEFT JOIN student_semesters ss ON ss.student_id=s.id AND ss.semester_id=@semester
        CROSS JOIN LATERAL (SELECT count(*) AS failed FROM course_results cr
            WHERE cr.student_id=s.id AND cr.semester_id=@semester AND NOT cr.passed) results
        WHERE {AdvisingScope.Students}
            AND (@status='ALL' OR s.study_status=@status)
            AND (@class IS NULL OR s.class_id=@class)
            AND (@search IS NULL OR s.full_name ILIKE @search OR s.student_code ILIKE @search)
        """;
    private const string Flags = "(NOT @warned OR ss.warning_level>0) AND (NOT @failed OR results.failed>0)";

    internal Task<object?> ListAsync(AdvisingScope scope, StudentFilter filter, CancellationToken ct) =>
        pages.ReadAsync(scope, filter.Semester, SemesterScope, filter, $"""
            SELECT count(*) FILTER (WHERE {Flags}), count(*),
                count(*) FILTER (WHERE ss.warning_level>0), count(*) FILTER (WHERE results.failed>0)
            {Filtered}
            """, $"""
            SELECT s.id, s.student_code, s.full_name, c.id, c.code, ss.average_score, ss.earned_credits,
                ss.warning_level, results.failed, (SELECT max(e.held_on) FROM advising_entries e
                    WHERE e.student_id=s.id AND (e.class_id=c.id OR @role<>'Lecturer') AND e.kind='COUNSELLING'), s.study_status
            {Filtered} AND {Flags}
            ORDER BY coalesce(ss.warning_level, 0) DESC, s.student_code LIMIT @size OFFSET @offset
            """, cmd =>
        {
            cmd.Parameters.AddWithValue("status", filter.Status);
            Sql.AddId(cmd, "class", filter.Class);
            cmd.Parameters.AddWithValue("warned", filter.Warned);
            cmd.Parameters.AddWithValue("failed", filter.Failed);
        }, r => new { students = r.GetInt64(1), warned = r.GetInt64(2), failed = r.GetInt64(3) },
        r => new
        {
            id = r.GetGuid(0), code = r.GetString(1), name = r.GetString(2), @class = ReadClass(r),
            averageScore = Sql.ReadValue<decimal>(r, 5), earnedCredits = Sql.ReadValue<short>(r, 6),
            warningLevel = Sql.ReadValue<short>(r, 7), failedCourses = r.GetInt64(8),
            lastCounselledOn = Sql.ReadValue<DateOnly>(r, 9), status = r.GetString(10)
        }, ct);

    internal async Task<object?> DetailAsync(AdvisingScope scope, Guid id, CancellationToken ct)
    {
        await using var connection = await database.OpenConnectionAsync(ct);
        await using var transaction = await connection.BeginTransactionAsync(IsolationLevel.RepeatableRead, ct);
        await using var find = new NpgsqlCommand($"""
            SELECT s.id, s.student_code, s.full_name, c.id, c.code, adviser.id, adviser.full_name,
                s.study_status, s.status_decided_on, t.id, t.code, {AdvisingScope.Studying}
            {AdvisingScope.StudentSource} LEFT JOIN semesters t ON t.id=s.status_semester_id
            WHERE s.id=@id AND {AdvisingScope.Students}
            """, connection, transaction);
        scope.Add(find);
        find.Parameters.AddWithValue("id", id);
        var student = (await Sql.ReadAllAsync(find, r => new
        {
            id = r.GetGuid(0), code = r.GetString(1), name = r.GetString(2), @class = ReadClass(r),
            adviser = r.IsDBNull(5) ? null : new NamedItem(r.GetGuid(5), r.GetString(6)),
            status = new
            {
                code = r.GetString(7), decidedOn = Sql.ReadValue<DateOnly>(r, 8),
                semester = r.IsDBNull(9) ? null : new Semester(r.GetGuid(9), r.GetString(10))
            },
            actions = new { canCounsel = r.GetBoolean(11) && AdvisingRules.CanWrite(scope, Sql.ReadValue<Guid>(r, 5)) }
        }, ct)).SingleOrDefault();
        if (student is null) return null;

        await using var findTerms = new NpgsqlCommand("""
            SELECT t.id, t.code, ss.average_score, ss.earned_credits, ss.warning_level
            FROM semesters t LEFT JOIN student_semesters ss ON ss.semester_id=t.id AND ss.student_id=@id
            WHERE ss.student_id IS NOT NULL OR EXISTS (
                SELECT 1 FROM course_results cr WHERE cr.semester_id=t.id AND cr.student_id=@id)
            ORDER BY t.starts_on DESC, t.code DESC
            """, connection, transaction);
        findTerms.Parameters.AddWithValue("id", id);
        var terms = await Sql.ReadAllAsync(findTerms, r => new
        {
            semester = new Semester(r.GetGuid(0), r.GetString(1)), averageScore = Sql.ReadValue<decimal>(r, 2),
            earnedCredits = Sql.ReadValue<short>(r, 3), warningLevel = Sql.ReadValue<short>(r, 4)
        }, ct);
        await using var findResults = new NpgsqlCommand("""
            SELECT cr.semester_id, c.code, c.name, c.credits, cr.class_code, cr.score, cr.passed
            FROM course_results cr JOIN courses c ON c.id=cr.course_id WHERE cr.student_id=@id ORDER BY c.code
            """, connection, transaction);
        findResults.Parameters.AddWithValue("id", id);
        var results = (await Sql.ReadAllAsync(findResults, r => (r.GetGuid(0), new
        {
            course = new { code = r.GetString(1), name = r.GetString(2), credits = r.GetInt16(3) },
            classCode = r.GetString(4), score = r.GetDecimal(5), passed = r.GetBoolean(6)
        }), ct)).ToLookup(row => row.Item1, row => row.Item2);
        return new
        {
            student.id, student.code, student.name, student.@class, student.adviser, student.status, student.actions,
            semesters = terms.Select(t => new
            {
                t.semester, t.averageScore, t.earnedCredits, t.warningLevel, results = results[t.semester.Id]
            }).ToArray()
        };
    }

    private static ClassName? ReadClass(NpgsqlDataReader r) => r.IsDBNull(3) ? null : new(r.GetGuid(3), r.GetString(4));
}
