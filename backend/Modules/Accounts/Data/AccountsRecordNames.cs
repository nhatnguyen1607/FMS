using Fms.Shared.Infrastructure;
using Npgsql;

namespace Fms.Accounts.Data;

internal sealed class AccountsRecordNames(NpgsqlDataSource source) : SqlRecordNames(source, new()
{
    ["users"] = People,
    ["sign_ins"] = People,
    ["report_exports"] = People,
    ["school_data"] = "SELECT record_id, 'Dữ liệu của các phòng', record_id FROM audit_logs WHERE record_type='school_data'",
    ["assignments"] = "SELECT a.id, u.full_name, a.id FROM assignments a JOIN users u ON u.id=a.user_id",
})
{
    private const string People = "SELECT id, full_name || coalesce(' (' || staff_code || ')',''), id FROM users";
}
