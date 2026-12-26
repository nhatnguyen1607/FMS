using Fms.Shared.Interfaces;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace Fms.Shared.Http;

/// <summary>Records what a person did without changing data: signing in or out, taking a file or an Excel report.</summary>
public static class AccessHistory
{
    public static async Task RecordAsync(HttpContext http, AuditEntry entry)
    {
        var ct = http.RequestAborted;
        await using var connection = await http.RequestServices.GetRequiredService<NpgsqlDataSource>().OpenConnectionAsync(ct);
        await using var transaction = await connection.BeginTransactionAsync(ct);
        await http.RequestServices.GetRequiredService<IAuditLog>().RecordAsync(connection, transaction, entry, ct);
        await transaction.CommitAsync(ct);
    }
}
