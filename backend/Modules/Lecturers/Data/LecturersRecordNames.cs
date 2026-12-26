using Fms.Shared.Infrastructure;
using Npgsql;

namespace Fms.Lecturers.Data;

internal sealed class LecturersRecordNames(NpgsqlDataSource source) : SqlRecordNames(source, new()
{
    ["lecturer_profiles"] = """
        SELECT p.user_id, u.full_name, p.user_id
        FROM lecturer_profiles p JOIN users u ON u.id=p.user_id
        """,
    ["lecturer_qualifications"] = "SELECT q.id, q.title || ' của ' || u.full_name, q.id FROM lecturer_qualifications q JOIN users u ON u.id=q.user_id",
    ["faculty_rules"] = "SELECT id, name, id FROM faculties",
    ["lecturer_workloads"] = """
        SELECT l.id, u.full_name || ', năm học ' || l.academic_year || '–' || (l.academic_year + 1), l.id
        FROM lecturer_workloads l JOIN users u ON u.id=l.user_id
        """,
});
