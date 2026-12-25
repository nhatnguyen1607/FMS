using Npgsql;

namespace Fms.Shared.Interfaces;

public interface INotificationSender
{
    /// <summary>Adds one message for each recipient inside the caller's transaction.</summary>
    Task SendAsync(NpgsqlConnection connection, NpgsqlTransaction transaction, Notification notification, CancellationToken ct);
}

public sealed record Notification(IReadOnlyCollection<Guid> Recipients, string Kind, string RecordType, Guid RecordId);
