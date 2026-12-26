using Fms.Shared.Http;
using Fms.Shared.Infrastructure;
using Npgsql;

namespace Fms.Teaching.Data;

internal sealed class TeachingRecordNames(NpgsqlDataSource source) : SqlRecordNames(source, new()
{
    ["teaching_plans"] = $"""
        SELECT p.id, d.name || ' · ' || {SemesterLabels.DisplayNameSql("s.code")}, p.id FROM teaching_plans p
        JOIN departments d ON d.id=p.department_id JOIN semesters s ON s.id=p.semester_id
        """,
    ["course_sections"] = "SELECT s.id, c.name || ' (' || s.class_code || ')', s.id FROM course_sections s JOIN courses c ON c.id=s.course_id",
});
