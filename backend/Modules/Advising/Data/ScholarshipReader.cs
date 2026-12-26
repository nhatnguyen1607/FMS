using Fms.Advising.Models;
using Fms.Shared.Infrastructure;
using Npgsql;
using NpgsqlTypes;

namespace Fms.Advising.Data;

internal sealed class ScholarshipReader(AdvisingPage pages)
{
    private const string Source = $"""
        {AdvisingScope.StudentSource}
        JOIN scholarship_awards w ON w.student_id=s.id
        WHERE {AdvisingScope.Students}
        """;
    private const string SemesterScope = $"EXISTS (SELECT 1 {Source} AND w.semester_id=t.id)";
    private const string Filters = """
        (@class IS NULL OR s.class_id=@class) AND (@cohort IS NULL OR w.cohort=@cohort)
        AND (@rank IS NULL OR w.rank=@rank)
        AND (@search IS NULL OR s.full_name ILIKE @search OR s.student_code ILIKE @search)
        """;

    internal Task<object?> ListAsync(AdvisingScope scope, ScholarshipFilter filter, CancellationToken ct) =>
        pages.ReadAsync(scope, filter.Semester, SemesterScope, filter, $"""
            SELECT count(*) FILTER (WHERE {Filters}), count(*),
                array_agg(DISTINCT w.cohort ORDER BY w.cohort), array_agg(DISTINCT w.rank ORDER BY w.rank)
            {Source} AND w.semester_id=@semester
            """, $"""
            SELECT w.id, w.cohort, w.program, w.number, s.id, s.student_code, s.full_name, w.class_code,
                w.average_score, w.conduct_score, w.rank, w.note
            {Source} AND w.semester_id=@semester AND {Filters}
            ORDER BY w.position LIMIT @size OFFSET @offset
            """, cmd =>
        {
            Sql.AddId(cmd, "class", filter.Class);
            cmd.Parameters.AddWithValue("cohort", NpgsqlDbType.Smallint, (object?)filter.Cohort ?? DBNull.Value);
            Sql.AddText(cmd, "rank", filter.Rank);
        }, r => new { students = r.GetInt64(1) }, r => new
        {
            id = r.GetGuid(0), cohort = r.GetInt16(1), program = r.GetString(2), number = r.GetInt32(3),
            student = new StudentName(r.GetGuid(4), r.GetString(5), r.GetString(6)), classCode = r.GetString(7),
            averageScore = r.GetDecimal(8), conductScore = r.GetInt16(9), rank = r.GetString(10), note = Sql.ReadText(r, 11)
        }, ct, r => new
        {
            cohorts = r.IsDBNull(2) ? [] : r.GetFieldValue<short[]>(2),
            ranks = r.IsDBNull(3) ? [] : r.GetFieldValue<string[]>(3)
        });
}
