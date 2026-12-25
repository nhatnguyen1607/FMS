using Fms.Lecturers.Interfaces;
using Fms.Research.Models;
using Fms.Shared.Http;
using Fms.Shared.Infrastructure;
using Fms.Shared.Interfaces;
using Npgsql;

namespace Fms.Research.Data;

/// <summary>An output that the current change has locked.</summary>
internal sealed record LockedOutput(OutputFacts Facts, OutputContent Content, DateTimeOffset Version);

/// <summary>Runs changes to one output. Every change starts with the same lock and the rule that allows it.</summary>
internal sealed class OutputChanges(NpgsqlDataSource database, IClosedYears closedYears, IAuditLog audit,
    INotificationSender notifications)
{
    internal Task<Change> StartAsync(Actor actor, CancellationToken ct) => Change.StartAsync(database, actor, audit, notifications, ct);

    /// <summary>With a version, the change is refused when somebody else saved the output after that version was read.</summary>
    internal async Task<Refusal?> RunAsync(Guid outputId, ResearchScope scope, Actor actor, Func<ResearchScope, OutputFacts, Refusal?> check,
        Func<Change, LockedOutput, Task<Refusal?>> save, CancellationToken ct, VersionCheck? version = null)
    {
        await using var change = await StartAsync(actor, ct);
        if (await LockAsync(change, outputId, scope) is not { } output) return OutputRules.Missing;
        return await SaveAsync(change, output, scope, check, save, version);
    }

    /// <summary>A co-author does not see the output before they are linked, so the scope is not asked.</summary>
    internal async Task<Refusal?> RunJoinAsync(Guid outputId, ResearchScope scope, Actor actor, Func<Change, LockedOutput, Task<Refusal?>> save,
        CancellationToken ct)
    {
        await using var change = await StartAsync(actor, ct);
        if (await LockAsync(change, outputId, null) is not { } output) return OutputRules.Missing;
        return await SaveAsync(change, output, scope, OutputRules.CheckJoin, save, null);
    }

    /// <summary>Refuses a change that counts for hours when the faculty of the output or one of these people has closed the year.</summary>
    internal async Task<Refusal?> CheckYearAsync(Change change, short academicYear, Guid? facultyId, IEnumerable<Guid> people) =>
        await closedYears.IsClosedAsync(change.Connection, change.Transaction, academicYear, facultyId, [.. people], change.Ct)
            ? new(409, IClosedYears.Problem)
            : null;

    internal Task<Refusal?> CheckYearAsync(Change change, LockedOutput output) => CheckYearAsync(change, output.Content.AcademicYear,
        output.Facts.FacultyId, output.Facts.Authors.Select(author => author.Id));

    private static async Task<Refusal?> SaveAsync(Change change, LockedOutput output, ResearchScope scope,
        Func<ResearchScope, OutputFacts, Refusal?> check, Func<Change, LockedOutput, Task<Refusal?>> save, VersionCheck? version)
    {
        if (check(scope, output.Facts) is { } refusal) return refusal;
        if (version is not null && version.Read != output.Version) return Refusal.Outdated;
        if (await save(change, output) is { } problem) return problem;
        await using (var touch = change.CreateCommand("UPDATE research_outputs SET updated_at = clock_timestamp() WHERE id=@id"))
        {
            touch.Parameters.AddWithValue("id", output.Facts.Id);
            await touch.ExecuteNonQueryAsync(change.Ct);
        }
        await change.CommitAsync();
        return null;
    }

    private static async Task<LockedOutput?> LockAsync(Change change, Guid outputId, ResearchScope? scope)
    {
        await using (var row = change.CreateCommand("SELECT id FROM research_outputs WHERE id=@id FOR UPDATE"))
        {
            row.Parameters.AddWithValue("id", outputId);
            await row.ExecuteNonQueryAsync(change.Ct);
        }
        await using var find = change.CreateCommand("");
        var authors = await ResearchSql.ReadAuthorsAsync(find, outputId, change.Ct);
        await using var command = change.CreateCommand($"""
            SELECT {ResearchSql.Status},o.declared_by,{ResearchSql.OutputFaculty},o.updated_at,{ResearchSql.ContentColumns}
            FROM research_outputs o WHERE o.id=@id {(scope is null ? "" : $"AND {ResearchSql.InScope}")}
            """);
        command.Parameters.AddWithValue("id", outputId);
        if (scope is not null) ResearchSql.AddScope(command, scope);
        return (await Sql.ReadAllAsync(command, reader =>
        {
            var content = ResearchSql.ReadContent(reader, 4);
            var facts = new OutputFacts(outputId, reader.GetString(0), reader.GetGuid(1), Sql.ReadValue<Guid>(reader, 2), content.TotalAuthors, authors);
            return new LockedOutput(facts, content, reader.GetFieldValue<DateTimeOffset>(3));
        }, change.Ct)).SingleOrDefault();
    }
}
