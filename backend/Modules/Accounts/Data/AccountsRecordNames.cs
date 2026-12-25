using Fms.Shared.Infrastructure;
using Npgsql;

namespace Fms.Accounts.Data;

internal sealed class AccountsRecordNames(NpgsqlDataSource source) : SqlRecordNames(source, new()
{
    ["users"] = "SELECT id, full_name, id FROM users WHERE id=ANY(@ids)",
    ["assignments"] = "SELECT a.id, u.full_name, a.id FROM assignments a JOIN users u ON u.id=a.user_id WHERE a.id=ANY(@ids)",
});
