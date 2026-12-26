using Fms.EOffice.Models;
using Fms.Shared.Infrastructure;
using Npgsql;

namespace Fms.EOffice.Data;

internal sealed class EOfficeRecordNames(NpgsqlDataSource database) : SqlRecordNames(database, new()
{
    ["requests"] = $"SELECT r.id,CASE WHEN {RequestScope.Submitted} THEN r.title ELSE 'Đơn chưa gửi' END || ' (' || r.code || ')',r.id FROM requests r",
    ["delegations"] = """
        SELECT d.id,u.full_name || ', từ ' || to_char(d.starts_on,'DD/MM/YYYY') || ' đến ' || to_char(d.ends_on,'DD/MM/YYYY'),d.id
        FROM delegations d JOIN users u ON u.id=d.vice_dean_id
        """,
});
