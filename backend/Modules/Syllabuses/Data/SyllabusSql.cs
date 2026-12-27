using Fms.Shared.Infrastructure;
using Fms.Syllabuses.Models;
using Npgsql;

namespace Fms.Syllabuses.Data;

/// <summary>Pieces of SQL that several stores share. Queries call a version s, its course c and the department of the course d.</summary>
internal static class SyllabusSql
{
    internal const string InScope = """
        ((@scope_faculty IS NULL OR d.faculty_id=@scope_faculty) AND (@scope_department IS NULL OR d.id=@scope_department)
            AND (@scope_courses IS NULL OR c.id=ANY(@scope_courses)))
        """;

    private const string HasViceDean = """
        EXISTS (SELECT 1 FROM assignments held JOIN users holder ON holder.id=held.user_id
            WHERE held.role='ViceDean' AND held.portfolio='training' AND held.faculty_id=d.faculty_id AND holder.status='ACTIVE')
        """;

    /// <summary>The step that is due. When the faculty lost its vice dean for training, the Dean is next.</summary>
    internal const string Status = $"""
        (CASE WHEN s.status='{SyllabusStatus.ViceDeanReview}' AND NOT {HasViceDean} THEN '{SyllabusStatus.DeanReview}' ELSE s.status END)
        """;

    /// <summary>
    /// The programmes whose outcomes a course supports: of every major the newest programme that has the course.
    /// </summary>
    private const string OfferedPrograms = """
        (SELECT DISTINCT ON (offered.major_id) offered.id FROM programs offered JOIN program_courses planned ON planned.program_id=offered.id
            WHERE planned.course_id=c.id ORDER BY offered.major_id,offered.first_cohort DESC,offered.id DESC)
        """;

    /// <summary>The outcome is called o.</summary>
    internal const string IsCurrentOutcome = $"(o.retired_at IS NULL AND o.program_id IN {OfferedPrograms})";

    internal const string OutdatedLinks = $"""
        (SELECT count(DISTINCT o.id)::int FROM course_outcomes own JOIN outcome_links link ON link.course_outcome_id=own.id
            JOIN program_outcomes o ON o.id=link.program_outcome_id WHERE own.syllabus_id=s.id AND NOT {IsCurrentOutcome})
        """;

    internal const string FactColumns = $"""
        s.id,s.course_id,{Status},s.written_by,d.id,d.faculty_id,{HasViceDean},
        (SELECT count(*)::int FROM course_outcomes own WHERE own.syllabus_id=s.id),{OutdatedLinks}
        """;

    internal const int FactWidth = 9;

    internal const string Joins = "FROM syllabuses s JOIN courses c ON c.id=s.course_id JOIN departments d ON d.id=c.department_id";

    internal static SyllabusFacts ReadFacts(NpgsqlDataReader reader) => new(reader.GetGuid(0), reader.GetGuid(1), reader.GetString(2),
        reader.GetGuid(3), reader.GetGuid(4), reader.GetGuid(5), reader.GetBoolean(6), reader.GetInt32(7), reader.GetInt32(8));

    internal static void AddScope(NpgsqlCommand command, SyllabusScope scope)
    {
        Sql.AddId(command, "scope_faculty", scope.FacultyId);
        Sql.AddId(command, "scope_department", scope.DepartmentId);
        command.Parameters.AddWithValue("scope_courses", NpgsqlTypes.NpgsqlDbType.Array | NpgsqlTypes.NpgsqlDbType.Uuid,
            (object?)scope.CourseIds?.ToArray() ?? DBNull.Value);
    }
}
