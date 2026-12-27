using Fms.Lecturers.Interfaces;
using Fms.Research.Models;
using Fms.Shared.Http;
using Fms.Shared.Infrastructure;
using Fms.Shared.Interfaces;

namespace Fms.Research.Data;

internal sealed partial class DeclarationStore
{
    internal async Task<Refusal?> JoinAsync(Guid id, string role, ResearchScope scope, Actor actor, CancellationToken ct)
    {
        await using var change = await changes.StartAsync(actor, ct);
        // A prospective author may only know the output from a match.
        if (await OutputChanges.LockAsync(change, id, null) is not { } output) return OutputRules.Missing;
        if (OutputRules.CheckJoin(scope, output.Facts) is { } refusal) return refusal;
        if (await RequestRoleAsync(change, id, scope.UserId) is not null)
            return new(409, "Yêu cầu liên kết của bạn đang chờ xác nhận.");
        if (await CheckRequestAsync(change, output, scope.UserId, role) is { } problem) return problem;
        await AddAuthorAsync(change, id, role, confirmed: false);
        await change.RecordAsync("research.join_requested", OutputChanges.Table, id, null, new { lecturerId = scope.UserId, role });
        await change.NotifyAsync("research.join_requested", OutputChanges.Table, id, [output.Facts.DeclaredBy]);
        await change.CommitAsync();
        return null;
    }

    internal async Task<Refusal?> LeaveAsync(Guid id, ResearchScope scope, Actor actor, CancellationToken ct)
    {
        await using var change = await changes.StartAsync(actor, ct);
        if (await OutputChanges.LockAsync(change, id, scope, allowWithdrawal: true) is not { } output) return OutputRules.Missing;
        var lecturerId = scope.UserId;
        if (await RequestRoleAsync(change, id, lecturerId) is { } role)
        {
            await RemoveAsync(change, id, lecturerId);
            await change.RecordAsync("research.join_withdrawn", OutputChanges.Table, id, new { lecturerId, role }, null);
        }
        else
        {
            if (OutputRules.CheckLeave(scope, output.Facts) is { } refusal) return refusal;
            if (await changes.CheckYearAsync(change, output) is { } closed) return closed;
            await RemoveAsync(change, id, lecturerId);
            await CheckAgainAsync(change, output);
            await OutputChanges.TouchAsync(change, id);
            await change.RecordAsync("research.author_left", OutputChanges.Table, id, new { lecturerId }, null);
            await change.NotifyAsync("research.author_left", OutputChanges.Table, id, [output.Facts.DeclaredBy]);
        }
        await change.CommitAsync();
        return null;
    }

    internal async Task<Refusal?> DecideAsync(Guid id, Guid lecturerId, bool confirm, VersionCheck version,
        ResearchScope scope, Actor actor, CancellationToken ct)
    {
        await using var change = await changes.StartAsync(actor, ct);
        if (await OutputChanges.LockAsync(change, id, scope) is not { } output) return OutputRules.Missing;
        if (OutputRules.CheckDecideAuthors(scope, output.Facts) is { } refusal) return refusal;
        if (await RequestRoleAsync(change, id, lecturerId) is not { } role)
            return new(404, "Không tìm thấy yêu cầu liên kết đang chờ xác nhận.");
        if (version.Check(output.Version) is { } stale) return stale;
        if (confirm)
        {
            if (OutputRules.CheckAddingAuthor(output.Facts) is { } approved) return approved;
            if (await CheckRequestAsync(change, output, lecturerId, role) is { } problem) return problem;
            await using var command = change.CreateCommand("""
                UPDATE research_authors SET confirmed_at=clock_timestamp(),updated_at=clock_timestamp()
                WHERE output_id=@id AND lecturer_id=@person AND confirmed_at IS NULL
                """);
            command.Parameters.AddWithValue("id", id);
            command.Parameters.AddWithValue("person", lecturerId);
            await command.ExecuteNonQueryAsync(ct);
            await CheckAgainAsync(change, output);
            await OutputChanges.TouchAsync(change, id);
            await change.RecordAsync("research.author_joined", OutputChanges.Table, id, null, new { lecturerId, role });
            await change.NotifyAsync("research.author_joined", OutputChanges.Table, id, [lecturerId]);
        }
        else
        {
            await RemoveAsync(change, id, lecturerId);
            await change.RecordAsync("research.join_declined", OutputChanges.Table, id, new { lecturerId, role }, null);
            await change.NotifyAsync("research.join_declined", OutputChanges.Table, id, [lecturerId]);
        }
        await change.CommitAsync();
        return null;
    }

    private async Task<Refusal?> CheckRequestAsync(Change change, LockedOutput output, Guid lecturerId, string role)
    {
        string[] roles = [.. output.Facts.Authors.Select(author => author.Role), role];
        if (OutputRules.CheckAuthors(output.Facts.TotalAuthors, roles) is { } refusal) return refusal;
        await using var command = change.CreateCommand($"""
            SELECT 1 FROM assignments a JOIN users u ON u.id=a.user_id
            WHERE a.user_id=@person AND a.role IN {HomeFaculty.AcademicRoles} AND u.status='ACTIVE' LIMIT 1 FOR SHARE
            """);
        command.Parameters.AddWithValue("person", lecturerId);
        if (await command.ExecuteScalarAsync(change.Ct) is null)
            return new(409, "Người yêu cầu không còn quyền kê khai công trình.");
        return await changes.CheckYearAsync(change, output.Content.AcademicYear, output.Facts.FacultyId, [lecturerId]);
    }

    private static async Task<string?> RequestRoleAsync(Change change, Guid id, Guid person)
    {
        await using var command = change.CreateCommand(
            "SELECT author_role FROM research_authors WHERE output_id=@id AND lecturer_id=@person AND confirmed_at IS NULL");
        command.Parameters.AddWithValue("id", id);
        command.Parameters.AddWithValue("person", person);
        return await command.ExecuteScalarAsync(change.Ct) as string;
    }

    private static async Task RemoveAsync(Change change, Guid id, Guid person)
    {
        await using var command = change.CreateCommand("DELETE FROM research_authors WHERE output_id=@id AND lecturer_id=@person");
        command.Parameters.AddWithValue("id", id);
        command.Parameters.AddWithValue("person", person);
        await command.ExecuteNonQueryAsync(change.Ct);
    }
}
