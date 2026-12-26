using Fms.EOffice.Models;
using Fms.Shared.Infrastructure;
using Npgsql;

namespace Fms.EOffice.Data;

internal sealed class EOfficeRecordNames(NpgsqlDataSource database) : SqlRecordNames(database, new()
{
    ["requests"] = $"SELECT r.id,CASE WHEN {RequestScope.Submitted} THEN r.code || ' · ' || r.title ELSE r.code END,r.id FROM requests r WHERE r.id=ANY(@ids)",
    ["delegations"] = """
        SELECT d.id,u.full_name || ' · ' || to_char(d.starts_on,'DD/MM/YYYY') || '–' || to_char(d.ends_on,'DD/MM/YYYY'),d.id
        FROM delegations d JOIN users u ON u.id=d.vice_dean_id WHERE d.id=ANY(@ids)
        """,
});
