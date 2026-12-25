using System.Net;
using Npgsql;

namespace Fms.Shared.Interfaces;

public interface IAuditLog
{
    /// <summary>Adds one history row inside the caller's transaction, so the change and its history are saved together.</summary>
    Task RecordAsync(NpgsqlConnection connection, NpgsqlTransaction transaction, AuditEntry entry, CancellationToken ct);
}

public sealed record Actor(Guid? UserId, IPAddress? IpAddress)
{
    /// <summary>FMS itself, for changes that no person made.</summary>
    public static readonly Actor System = new(null, null);
}

public sealed record AuditEntry(Actor Actor, string Action, string RecordType, Guid RecordId, object? OldValue, object? NewValue);
