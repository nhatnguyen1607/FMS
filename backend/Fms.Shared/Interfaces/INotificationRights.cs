namespace Fms.Shared.Interfaces;

/// <summary>
/// A module whose messages tell something sensitive names those kinds here. The right is checked when a message is read, not when it is sent.
/// </summary>
public interface INotificationRights
{
    IReadOnlyCollection<string> Kinds { get; }

    /// <summary>The records about which the person may read these kinds of messages now.</summary>
    Task<IReadOnlyCollection<Guid>> FindReadableAsync(ICurrentUser user, CancellationToken ct);
}
