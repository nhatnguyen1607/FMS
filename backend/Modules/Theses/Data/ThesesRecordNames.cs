using Fms.Shared.Infrastructure;
using Npgsql;

namespace Fms.Theses.Data;

internal sealed class ThesesRecordNames(NpgsqlDataSource source) : SqlRecordNames(source, new()
{
    ["theses"] = """
        SELECT t.id, s.full_name || ' · ' || t.title_vi, t.id
        FROM theses t JOIN students s ON s.id=t.student_id WHERE t.id=ANY(@ids)
        """,
    ["thesis_councils"] = "SELECT id, name, id FROM thesis_councils WHERE id=ANY(@ids)",
});
