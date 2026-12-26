using Fms.Shared.Infrastructure;
using Npgsql;

namespace Fms.EOffice.Data;

internal sealed class EOfficeRecordNames(NpgsqlDataSource database) : SqlRecordNames(database, new()
{
    ["requests"] = "SELECT id,code || ' · ' || title,id FROM requests WHERE id=ANY(@ids)",
    ["delegations"] = """
        SELECT d.id,u.full_name || ' · ' || to_char(d.starts_on,'DD/MM/YYYY') || '–' || to_char(d.ends_on,'DD/MM/YYYY'),d.id
        FROM delegations d JOIN users u ON u.id=d.vice_dean_id WHERE d.id=ANY(@ids)
        """,
});
