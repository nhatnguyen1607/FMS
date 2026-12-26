using Fms.Shared.Interfaces;
using Npgsql;

namespace Fms.Notifications.Data;

internal sealed class NotificationAccess(IEnumerable<INotificationRights> rights)
{
    internal const string Readable = """
        (user_id=@user AND (kind<>ALL(@limited_kinds)
            OR (kind, record_id) IN (SELECT * FROM unnest(@readable_kinds, @readable_records))))
        """;

    internal async Task AddAsync(NpgsqlCommand command, ICurrentUser user, CancellationToken ct)
    {
        var readable = new List<(string Kind, Guid Record)>();
        foreach (var source in rights)
        {
            var records = await source.FindReadableAsync(user, ct);
            readable.AddRange(source.Kinds.SelectMany(kind => records.Select(record => (kind, record))));
        }
        command.Parameters.AddWithValue("user", user.Id);
        command.Parameters.AddWithValue("limited_kinds", rights.SelectMany(source => source.Kinds).ToArray());
        command.Parameters.AddWithValue("readable_kinds", readable.Select(pair => pair.Kind).ToArray());
        command.Parameters.AddWithValue("readable_records", readable.Select(pair => pair.Record).ToArray());
    }
}
