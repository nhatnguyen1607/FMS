using Fms.Shared.Infrastructure;
using Npgsql;

namespace Fms.Teaching.Data;

internal sealed class TeachingRecordNames(NpgsqlDataSource source) : SqlRecordNames(source, new()
{
    ["teaching_plans"] = """
        SELECT p.id, d.name || ' · ' || s.code, p.id FROM teaching_plans p
        JOIN departments d ON d.id=p.department_id JOIN semesters s ON s.id=p.semester_id WHERE p.id=ANY(@ids)
        """,
    ["course_sections"] = "SELECT id, class_code, id FROM course_sections WHERE id=ANY(@ids)",
});
