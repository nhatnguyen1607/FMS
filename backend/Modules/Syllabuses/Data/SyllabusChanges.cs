using Fms.Shared.Http;
using Fms.Shared.Infrastructure;
using Fms.Shared.Interfaces;
using Fms.Syllabuses.Models;
using Npgsql;

namespace Fms.Syllabuses.Data;

/// <summary>Runs changes to one version. Every change starts with the same lock and the rule that allows it.</summary>
internal sealed class SyllabusChanges(NpgsqlDataSource database, IAuditLog audit, INotificationSender notifications)
{
    internal const string Table = "syllabuses";

    internal Task<Change> StartAsync(Actor actor, CancellationToken ct) => Change.StartAsync(database, actor, audit, notifications, ct);

    /// <summary>The change is refused when somebody else saved the version after the person read it.</summary>
    internal async Task<Refusal?> RunAsync(Guid id, VersionCheck version, SyllabusScope scope, Actor actor,
        Func<SyllabusScope, SyllabusFacts, Refusal?> check, Func<Change, SyllabusFacts, Task<Refusal?>> save, CancellationToken ct)
    {
        await using var change = await StartAsync(actor, ct);
        if (await LockAsync(change, id, scope) is not var (syllabus, savedAt)) return SyllabusRules.Missing;
        // Somebody who still has the old step on screen has to look again before anything is decided.
        if (version.Read != savedAt) return Refusal.Outdated;
        if (check(scope, syllabus) is { } refusal) return refusal;
        if (await save(change, syllabus) is { } problem) return problem;
        await using (var touch = change.CreateCommand("UPDATE syllabuses SET updated_at = clock_timestamp() WHERE id=@id"))
        {
            touch.Parameters.AddWithValue("id", id);
            await touch.ExecuteNonQueryAsync(ct);
        }
        await change.CommitAsync();
        return null;
    }

    private static async Task<(SyllabusFacts Syllabus, DateTimeOffset SavedAt)?> LockAsync(Change change, Guid id, SyllabusScope scope)
    {
        await using (var row = change.CreateCommand("SELECT id FROM syllabuses WHERE id=@id FOR UPDATE"))
        {
            row.Parameters.AddWithValue("id", id);
            await row.ExecuteNonQueryAsync(change.Ct);
        }
        await using var command = change.CreateCommand(
            $"SELECT {SyllabusSql.FactColumns},s.updated_at {SyllabusSql.Joins} WHERE s.id=@id AND {SyllabusSql.InScope}");
        command.Parameters.AddWithValue("id", id);
        SyllabusSql.AddScope(command, scope);
        var found = await Sql.ReadAllAsync(command,
            reader => (SyllabusSql.ReadFacts(reader), reader.GetFieldValue<DateTimeOffset>(SyllabusSql.FactWidth)), change.Ct);
        return found.Count == 0 ? null : found[0];
    }
}
