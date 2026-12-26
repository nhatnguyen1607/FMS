using System.Data;
using Fms.Advising.Models;
using Fms.Shared.Infrastructure;
using Npgsql;

namespace Fms.Advising.Data;

internal sealed class AdvisingPage(NpgsqlDataSource database)
{
    internal async Task<object?> ReadAsync(AdvisingScope scope, Guid? requested, string semesterScope,
        AdvisingFilter filter, string totals, string page, Action<NpgsqlCommand> add,
        Func<NpgsqlDataReader, object> readCounts, Func<NpgsqlDataReader, object> readItem, CancellationToken ct,
        Func<NpgsqlDataReader, object>? readChoices = null)
    {
        await using var connection = await database.OpenConnectionAsync(ct);
        await using var transaction = await connection.BeginTransactionAsync(IsolationLevel.RepeatableRead, ct);
        var semester = await FindSemesterAsync(connection, transaction, scope, requested, semesterScope, ct);
        if (requested is not null && semester is null) return null;
        object? choices = null;
        var (total, counts, items) = await Sql.ReadPageAsync(connection, transaction, totals, page,
            AddParameters, row =>
            {
                var summary = readCounts(row);
                choices = readChoices?.Invoke(row);
                return summary;
            }, readItem, ct);
        if (choices is not null) return new { semester, items, total, filter.Page, filter.PageSize, counts, choices };
        return new { semester, items, total, filter.Page, filter.PageSize, counts };

        void AddParameters(NpgsqlCommand query)
        {
            filter.Add(query, scope);
            Sql.AddId(query, "semester", semester?.Id);
            add(query);
        }
    }

    internal static async Task<Semester?> FindSemesterAsync(NpgsqlConnection connection, NpgsqlTransaction transaction,
        AdvisingScope scope, Guid? requested, string defaultScope, CancellationToken ct, Action<NpgsqlCommand>? add = null)
    {
        await using var command = new NpgsqlCommand($"""
            SELECT t.id, t.code FROM semesters t
            WHERE ( @requested IS NOT NULL AND t.id=@requested ) OR ( @requested IS NULL AND ({defaultScope}) )
            ORDER BY t.starts_on DESC, t.code DESC LIMIT 1
            """, connection, transaction);
        scope.Add(command);
        Sql.AddId(command, "requested", requested);
        add?.Invoke(command);
        return (await Sql.ReadAllAsync(command, r => new Semester(r.GetGuid(0), r.GetString(1)), ct)).SingleOrDefault();
    }
}

internal sealed record Semester(Guid Id, string Code);
internal sealed record StudentName(Guid Id, string Code, string Name);
internal sealed record ClassName(Guid Id, string Code);
internal sealed record NamedItem(Guid Id, string Name);
