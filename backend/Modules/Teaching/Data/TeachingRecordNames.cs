using Fms.Shared.Http;
using Fms.Shared.Infrastructure;
using Npgsql;

namespace Fms.Teaching.Data;

internal sealed class TeachingRecordNames(NpgsqlDataSource source) : SqlRecordNames(source, new()
{
    ["teaching_plans"] = Plans,
    // A message about the reader's own classes in a plan. It opens their timetable, not the plan.
    ["own_teaching"] = Plans,
    ["course_sections"] = "SELECT s.id, c.name || ' (' || s.class_code || ')', s.id FROM course_sections s JOIN courses c ON c.id=s.course_id",
})
{
    private static string Plans => $"""
        SELECT p.id, d.name || ' · ' || {SemesterLabels.DisplayNameSql("s.code")}, p.id FROM teaching_plans p
        JOIN departments d ON d.id=p.department_id JOIN semesters s ON s.id=p.semester_id
        """;
}
