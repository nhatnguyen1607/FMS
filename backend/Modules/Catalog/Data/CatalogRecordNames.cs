using Fms.Shared.Http;
using Fms.Shared.Infrastructure;
using Npgsql;

namespace Fms.Catalog.Data;

internal sealed class CatalogRecordNames(NpgsqlDataSource source) : SqlRecordNames(source, new()
{
    ["semesters"] = $"SELECT id, {SemesterLabels.DisplayNameSql("code")}, id FROM semesters",
    ["majors"] = "SELECT id, name || coalesce(' (' || code || ')',''), id FROM majors",
    ["courses"] = "SELECT id, name || coalesce(' (' || code || ')',''), id FROM courses",
    ["students"] = "SELECT id, full_name || coalesce(' (' || student_code || ')',''), id FROM students",
    ["student_classes"] = "SELECT id, 'Lớp ' || code, id FROM student_classes",
    ["programs"] = "SELECT id, name || coalesce(' (' || code || ')',''), id FROM programs",
    ["program_outcomes"] = "SELECT id, code, program_id FROM program_outcomes",
});
