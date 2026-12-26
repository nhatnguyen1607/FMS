using Fms.Advising.Models;
using Fms.Shared.Infrastructure;
using Fms.Shared.Interfaces;
using Npgsql;

namespace Fms.Advising.Data;

internal sealed class WarningMessageRights(NpgsqlDataSource source) : INotificationRights
{
    internal const string Kind = "class_warnings.received";

    public IReadOnlyCollection<string> Kinds { get; } = [Kind];

    public async Task<IReadOnlyCollection<Guid>> FindReadableAsync(ICurrentUser user, CancellationToken ct)
    {
        var scope = new AdvisingScope(user.Id, user.Active);
        if (!AdvisingRules.Warnings(scope)) return [];
        await using var command = source.CreateCommand($"""
            SELECT c.id FROM student_classes c
            {AdvisingScope.CurrentAdviser}
            WHERE {AdvisingScope.Classes} AND a.lecturer_id=@person
            """);
        scope.Add(command);
        return await Sql.ReadAllAsync(command, row => row.GetGuid(0), ct);
    }
}
