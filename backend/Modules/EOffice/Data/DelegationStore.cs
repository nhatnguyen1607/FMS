using Fms.EOffice.Models;
using Fms.Shared.Http;
using Fms.Shared.Infrastructure;
using Fms.Shared.Interfaces;
using Npgsql;

namespace Fms.EOffice.Data;

internal sealed record DelegationInput(Guid? ViceDeanId, DateOnly? StartsOn, DateOnly? EndsOn, string? Covers);
internal sealed record ViceDean(Guid Id, string Name, string? Portfolio);
internal sealed record DelegationItem(Guid Id, ViceDean ViceDean, DateOnly StartsOn, DateOnly EndsOn, string DelegatedBy,
    DateTime? EndedAt, string State, string Covers);

internal sealed class DelegationStore(NpgsqlDataSource database, IAuditLog audit, INotificationSender messages)
{
    private const string Table = "delegations";
    private const string Candidates = """
        SELECT DISTINCT ON (u.id) u.id,u.full_name,a.portfolio
        FROM assignments a JOIN users u ON u.id=a.user_id
        WHERE a.faculty_id=@faculty AND a.role='ViceDean' AND u.status='ACTIVE' AND u.id<>@person
        ORDER BY u.id,a.portfolio
        """;
    private const string Items = $"""
        SELECT d.id,d.vice_dean_id,u.full_name,candidate.portfolio,d.starts_on,d.ends_on,author.full_name,d.ended_at,
            CASE WHEN NOT {DelegationSql.Open} THEN 'ENDED' WHEN d.starts_on>{VietnamDate.Today} THEN 'UPCOMING' ELSE 'ACTIVE' END,d.covers
        FROM delegations d JOIN users u ON u.id=d.vice_dean_id JOIN users author ON author.id=d.delegated_by
        LEFT JOIN LATERAL (SELECT a.portfolio FROM assignments a WHERE a.user_id=d.vice_dean_id AND a.faculty_id=d.faculty_id
            AND a.role='ViceDean' ORDER BY a.portfolio LIMIT 1) candidate ON true
        WHERE d.faculty_id=@faculty
        """;

    internal async Task<object> ReadAsync(RequestScope scope, CancellationToken ct)
    {
        await using var command = database.CreateCommand($"{Items} ORDER BY d.created_at DESC,d.id");
        scope.Add(command);
        var items = await Sql.ReadAllAsync(command, ReadItem, ct);
        await using var candidates = database.CreateCommand($"SELECT * FROM ({Candidates}) options ORDER BY full_name,id");
        scope.Add(candidates);
        return new
        {
            items, candidates = await Sql.ReadAllAsync(candidates, row => new ViceDean(row.GetGuid(0), row.GetString(1),
            Sql.ReadText(row, 2)), ct)
        };
    }

    internal async Task<(Guid? Id, Refusal? Refusal)> CreateAsync(DelegationInput input, RequestScope scope, Actor actor, CancellationToken ct)
    {
        await using var change = await Change.StartAsync(database, actor, audit, messages, ct);
        // Two inserts at once would wait for each other in the exclusion constraint until PostgreSQL stops one of them.
        await change.LockTextAsync($"delegations:{scope.Faculty}");
        if (!await HoldDeanRoleAsync(change, scope)) return (null, Refusal.NotAllowed);
        await using var date = change.CreateCommand($"SELECT {VietnamDate.Today}");
        var today = (DateOnly)(await date.ExecuteScalarAsync(ct))!;
        if (input.StartsOn is not { } start || input.EndsOn is not { } end || start < today || end < start)
            return (null, new(400, "Ngày bắt đầu không được trước hôm nay và ngày kết thúc không được trước ngày bắt đầu."));

        await using var candidate = change.CreateCommand($"SELECT id FROM ({Candidates}) options WHERE id=@candidate");
        var covers = input.Covers ?? "REQUESTS";
        if (covers is not ("REQUESTS" or "ALL")) return (null, new(400, "Hãy chọn việc được ủy quyền."));
        scope.Add(candidate);
        Sql.AddId(candidate, "candidate", input.ViceDeanId);
        if (await candidate.ExecuteScalarAsync(ct) is not Guid viceDean) return (null, new(400, "Hãy chọn một Phó Trưởng khoa của Khoa."));
        try
        {
            await using var command = change.CreateCommand("""
                INSERT INTO delegations (faculty_id,vice_dean_id,starts_on,ends_on,delegated_by,covers)
                VALUES (@faculty,@candidate,@startsOn,@endsOn,@person,@covers) RETURNING id
                """);
            scope.Add(command);
            command.Parameters.AddWithValue("candidate", viceDean);
            command.Parameters.AddWithValue("startsOn", start);
            command.Parameters.AddWithValue("endsOn", end);
            command.Parameters.AddWithValue("covers", covers);
            var id = (Guid)(await command.ExecuteScalarAsync(ct))!;
            await change.RecordAsync("delegation.created", Table, id, null, new { viceDeanId = viceDean, startsOn = start, endsOn = end, covers });
            await change.NotifyAsync("delegation.created", Table, id, [viceDean]);
            await change.CommitAsync();
            return (id, null);
        }
        catch (PostgresException conflict) when (conflict.SqlState == PostgresErrorCodes.ExclusionViolation &&
            conflict.ConstraintName == "delegations_one_at_a_time")
        {
            return (null, new(409, "Khoa đã có ủy quyền trong khoảng thời gian này."));
        }
    }

    internal async Task<Refusal?> EndAsync(Guid id, RequestScope scope, Actor actor, CancellationToken ct)
    {
        await using var change = await Change.StartAsync(database, actor, audit, messages, ct);
        await using var read = change.CreateCommand($"{Items} AND d.id=@id FOR UPDATE OF d");
        scope.Add(read);
        read.Parameters.AddWithValue("id", id);
        var delegation = (await Sql.ReadAllAsync(read, ReadItem, ct)).SingleOrDefault();
        if (delegation is null) return new(404, "Không tìm thấy ủy quyền trong phạm vi của bạn.");
        if (delegation.State == "ENDED") return new(409, "Ủy quyền đã kết thúc.");
        await EndAsync(change, id, [delegation.ViceDean.Id]);
        await change.CommitAsync();
        return null;
    }

    internal static async Task EndAsync(Change change, Guid id, IEnumerable<Guid> people)
    {
        await using var command = change.CreateCommand("""
            UPDATE delegations SET ended_at=clock_timestamp(),updated_at=clock_timestamp() WHERE id=@id RETURNING ended_at
            """);
        command.Parameters.AddWithValue("id", id);
        var endedAt = (DateTime)(await command.ExecuteScalarAsync(change.Ct))!;
        await change.RecordAsync("delegation.ended", Table, id, new { endedAt = (DateTime?)null }, new { endedAt });
        await change.NotifyAsync("delegation.ended", Table, id, people);
    }

    /// <summary>The role cannot be taken away before the new delegation is saved, so the revocation always finds it.</summary>
    private static async Task<bool> HoldDeanRoleAsync(Change change, RequestScope scope)
    {
        await using var command = change.CreateCommand("""
            SELECT 1 FROM assignments WHERE user_id=@person AND faculty_id=@faculty AND role='Dean' FOR SHARE
            """);
        scope.Add(command);
        return await command.ExecuteScalarAsync(change.Ct) is not null;
    }

    private static DelegationItem ReadItem(NpgsqlDataReader row) =>
        new(row.GetGuid(0), new(row.GetGuid(1), row.GetString(2), Sql.ReadText(row, 3)), row.GetFieldValue<DateOnly>(4),
            row.GetFieldValue<DateOnly>(5), row.GetString(6), Sql.ReadValue<DateTime>(row, 7), row.GetString(8), row.GetString(9));
}
