using Fms.Shared.Infrastructure;
using Fms.Shared.Interfaces;
using Npgsql;

namespace Fms.EOffice.Data;

/// <summary>A delegation passes on the right of one Dean, so it ends when that person is no longer the Dean of the faculty.</summary>
internal sealed class DelegationRevocation(IAuditLog audit, INotificationSender messages) : IRoleRevocation
{
    public async Task HandleAsync(NpgsqlConnection connection, NpgsqlTransaction transaction, Actor actor, RevokedRole revoked, CancellationToken ct)
    {
        if (revoked.Role != "Dean") return;
        var change = new Change(connection, transaction, actor, audit, messages, ct);
        await using var find = change.CreateCommand($"""
            SELECT d.id,d.vice_dean_id FROM delegations d
            WHERE d.delegated_by=@dean AND d.faculty_id=@faculty AND {DelegationSql.Open} ORDER BY d.id FOR UPDATE
            """);
        find.Parameters.AddWithValue("dean", revoked.UserId);
        Sql.AddId(find, "faculty", revoked.FacultyId);
        foreach (var (id, viceDean) in await Sql.ReadAllAsync(find, row => (row.GetGuid(0), row.GetGuid(1)), ct))
            await DelegationStore.EndAsync(change, id, [viceDean, revoked.UserId]);
    }
}
