using Fms.Shared.Infrastructure;
using Npgsql;

namespace Fms.Lecturers.Data;

internal sealed class LecturersRecordNames(NpgsqlDataSource source) : SqlRecordNames(source, new()
{
    ["lecturer_profiles"] = """
        SELECT p.user_id, u.full_name, p.user_id
        FROM lecturer_profiles p JOIN users u ON u.id=p.user_id WHERE p.user_id=ANY(@ids)
        """,
    ["lecturer_qualifications"] = "SELECT id, title, id FROM lecturer_qualifications WHERE id=ANY(@ids)",
    ["faculty_rules"] = "SELECT id, name, id FROM faculties WHERE id=ANY(@ids)",
    ["lecturer_workloads"] = """
        SELECT l.id, u.full_name || ' · ' || l.academic_year || '-' || (l.academic_year + 1), l.id
        FROM lecturer_workloads l JOIN users u ON u.id=l.user_id WHERE l.id=ANY(@ids)
        """,
});
