using Fms.Shared.Infrastructure;
using Npgsql;

namespace Fms.Syllabuses.Data;

internal sealed class SyllabusesRecordNames(NpgsqlDataSource source) : SqlRecordNames(source, new()
{
    ["syllabuses"] = """
        SELECT s.id, c.name || ' · phiên bản ' || s.version_no, c.id
        FROM syllabuses s JOIN courses c ON c.id=s.course_id WHERE s.id=ANY(@ids)
        """,
});
