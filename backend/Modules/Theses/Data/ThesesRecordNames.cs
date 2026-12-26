using Fms.Shared.Infrastructure;
using Npgsql;

namespace Fms.Theses.Data;

internal sealed class ThesesRecordNames(NpgsqlDataSource source) : SqlRecordNames(source, new()
{
    ["theses"] = """
        SELECT t.id, t.title_vi || ' · ' || s.full_name || ' (' || s.student_code || ')', t.id
        FROM theses t JOIN students s ON s.id=t.student_id
        UNION ALL
        SELECT a.record_id, (a.old_value->>'titleVi') || ' · ' || s.full_name || ' (' || s.student_code || ')', a.record_id
        FROM audit_logs a JOIN students s ON s.id=(a.old_value->>'studentId')::uuid
        WHERE a.action='thesis.cancelled' AND a.record_type='theses'
        """,
    ["thesis_councils"] = "SELECT id, name, id FROM thesis_councils",
});
