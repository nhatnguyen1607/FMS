using Fms.Shared.Infrastructure;
using Npgsql;

namespace Fms.Advising.Data;

internal sealed class AdvisingRecordNames(NpgsqlDataSource database) : SqlRecordNames(database, new()
{
    ["advising_entries"] = """
        SELECT e.id, CASE e.kind WHEN 'CLASS_MEETING' THEN 'Họp lớp ' ELSE 'Tư vấn học tập, lớp ' END
            || c.code || ', ' || to_char(e.held_on,'DD/MM/YYYY'), e.id
        FROM advising_entries e JOIN student_classes c ON c.id=e.class_id
        """,
});
