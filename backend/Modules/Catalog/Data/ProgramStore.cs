using Fms.Catalog.Models;
using Fms.Shared.Infrastructure;
using Npgsql;

namespace Fms.Catalog.Data;

/// <summary>Reads the programmes of the faculties in the scope of the caller.</summary>
internal sealed class ProgramStore(NpgsqlDataSource database)
{
    private const string Summaries = """
        SELECT p.id,p.code,p.name,m.name,f.id,f.name,p.first_cohort,
            (SELECT (min(newer.first_cohort)-1)::smallint FROM programs newer WHERE newer.major_id=p.major_id AND newer.first_cohort>p.first_cohort),
            (SELECT count(*)::int FROM program_courses pc WHERE pc.program_id=p.id),
            (SELECT count(*)::int FROM program_outcomes o WHERE o.program_id=p.id AND o.retired_at IS NULL)
        FROM programs p JOIN majors m ON m.id=p.major_id JOIN faculties f ON f.id=m.faculty_id
        WHERE (@scope_faculty IS NULL OR f.id=@scope_faculty)
        """;

    internal async Task<List<ProgramSummary>> ListAsync(CourseScope scope, CancellationToken ct)
    {
        await using var command = database.CreateCommand($"{Summaries} ORDER BY f.name,m.name,p.first_cohort DESC");
        Sql.AddId(command, "scope_faculty", scope.FacultyId);
        return await Sql.ReadAllAsync(command, ReadSummary, ct);
    }

    /// <summary>Returns null when there is no such programme in the scope.</summary>
    internal async Task<ProgramDetail?> FindOneAsync(Guid id, CourseScope scope, CancellationToken ct)
    {
        await using var connection = await database.OpenConnectionAsync(ct);
        await using var find = new NpgsqlCommand($"{Summaries} AND p.id=@id", connection);
        Sql.AddId(find, "scope_faculty", scope.FacultyId);
        find.Parameters.AddWithValue("id", id);
        if ((await Sql.ReadAllAsync(find, ReadSummary, ct)).SingleOrDefault() is not { } program) return null;

        await using var courses = new NpgsqlCommand("""
            SELECT c.code,c.name,c.credits,d.name,pc.knowledge_block,pc.planned_semester
            FROM program_courses pc JOIN courses c ON c.id=pc.course_id JOIN departments d ON d.id=c.department_id
            WHERE pc.program_id=@id ORDER BY pc.planned_semester NULLS LAST,c.code
            """, connection);
        courses.Parameters.AddWithValue("id", id);
        var planned = await Sql.ReadAllAsync(courses, reader => new PlannedCourse(reader.GetString(0), reader.GetString(1), reader.GetInt16(2),
            reader.GetString(3), reader.GetString(4), Sql.ReadValue<short>(reader, 5)), ct);

        await using var outcomes = new NpgsqlCommand(
            "SELECT code,content FROM program_outcomes WHERE program_id=@id AND retired_at IS NULL ORDER BY length(code),code", connection);
        outcomes.Parameters.AddWithValue("id", id);
        return new(program, planned, await Sql.ReadAllAsync(outcomes, reader => new ProgramOutcome(reader.GetString(0), reader.GetString(1)), ct));
    }

    private static ProgramSummary ReadSummary(NpgsqlDataReader reader) => new(reader.GetGuid(0), reader.GetString(1), reader.GetString(2),
        reader.GetString(3), reader.GetGuid(4), reader.GetString(5), reader.GetInt16(6), Sql.ReadValue<short>(reader, 7), reader.GetInt32(8), reader.GetInt32(9));
}
