using Fms.Shared.Infrastructure;
using Npgsql;

namespace Fms.Theses.Data;

internal sealed class ThesesRecordNames(NpgsqlDataSource source) : SqlRecordNames(source, new()
{
    ["theses"] = """
        SELECT t.id, t.title_vi || ' · ' || s.full_name || ' (' || s.student_code || ')', t.id
        FROM theses t JOIN students s ON s.id=t.student_id
        """,
    ["thesis_councils"] = "SELECT id, name, id FROM thesis_councils",
});
