using Fms.Lecturers.Interfaces;
using Fms.Lecturers.Models;
using Fms.Shared.Http;
using Fms.Shared.Infrastructure;
using Fms.Shared.Interfaces;
using Npgsql;
using NpgsqlTypes;

namespace Fms.Lecturers.Data;

/// <summary>
/// Keeps the numbers that a faculty decides. A number that changes loses its approval and is not used until the Dean approves it
/// again. Callers check the role first.
/// </summary>
internal sealed class RuleStore(NpgsqlDataSource database, IEnumerable<IRuleFollower> followers, IAuditLog audit,
    INotificationSender notifications)
{
    private const string Table = "faculty_rules";
    private static readonly Refusal Closed = new(409, IClosedYears.Problem);

    internal async Task<RuleSheet> ReadAsync(RuleScope scope, short academicYear, CancellationToken ct)
    {
        var facultyId = scope.FacultyId;
        await using var connection = await database.OpenConnectionAsync(ct);
        var (rules, version) = await ReadRulesAsync(connection, facultyId, academicYear, ct);
        var isClosed = await ClosedYears.FindAsync(connection, academicYear, facultyId, [], ct);
        return new(facultyId, academicYear, version, rules, isClosed, scope.CanEdit && !isClosed,
            scope.CanApprove && !isClosed && rules.Any(rule => rule.ApprovedAt is null));
    }

    internal Task<Refusal?> SaveAsync(Guid facultyId, short academicYear, List<RuleValue> sent, VersionCheck version, Actor actor,
        CancellationToken ct) =>
        RunAsync(facultyId, academicYear, version, actor, async (change, saved) =>
        {
            if (!await HasYearAsync(change, academicYear)) return new(400, "Năm học này chưa có trong dữ liệu của Phòng Đào tạo.");
            var old = saved.Select(rule => rule.Rule).ToLookup(rule => RuleCatalogue.GroupOf(rule.Code));
            var next = sent.ToLookup(rule => RuleCatalogue.GroupOf(rule.Code));
            var changed = old.Select(group => group.Key).Union(next.Select(group => group.Key))
                .Where(group => !old[group].ToHashSet().SetEquals(next[group])).ToList();
            if (changed.Count == 0) return null;

            await RemoveAsync(change, facultyId, academicYear, [.. changed.SelectMany(group => old[group]).Select(rule => rule.Code)]);
            foreach (var rule in changed.SelectMany(group => next[group])) await AddAsync(change, facultyId, academicYear, rule);
            await change.RecordAsync("faculty_rules.saved", Table, facultyId, new { academicYear, rules = changed.SelectMany(group => old[group]) },
                new { academicYear, rules = changed.SelectMany(group => next[group]) });
            await change.NotifyAsync("faculty_rules.saved", Table, facultyId, await change.FindPeopleAsync(Change.DeansOfFaculty, facultyId));
            return null;
        }, ct);

    internal Task<Refusal?> ApproveAsync(Guid facultyId, short academicYear, VersionCheck version, Actor actor, CancellationToken ct) =>
        RunAsync(facultyId, academicYear, version, actor, async (change, saved) =>
        {
            var waiting = saved.Where(rule => rule.ApprovedAt is null).Select(rule => rule.Rule).ToList();
            if (waiting.Count == 0) return new(409, "Không có số nào đang chờ duyệt.");
            await using var command = change.CreateCommand("""
                UPDATE faculty_rules SET approved_by=@person, approved_at=now()
                WHERE faculty_id=@faculty AND academic_year=@year AND approved_at IS NULL
                """);
            AddPlace(command, facultyId, academicYear);
            command.Parameters.AddWithValue("person", change.ActorId);
            await command.ExecuteNonQueryAsync(ct);
            await change.RecordAsync("faculty_rules.approved", Table, facultyId, null, new { academicYear, rules = waiting });
            await change.NotifyAsync("faculty_rules.approved", Table, facultyId,
                await change.FindPeopleAsync(Change.SecretariesOfFaculty, facultyId));
            return null;
        }, ct);

    private async Task<Refusal?> RunAsync(Guid facultyId, short academicYear, VersionCheck version, Actor actor,
        Func<Change, List<FacultyRule>, Task<Refusal?>> save, CancellationToken ct)
    {
        await using var change = await Change.StartAsync(database, actor, audit, notifications, ct);
        await ClosedYears.LockAsync(change, academicYear);
        if (await ClosedYears.FindAsync(change.Connection, academicYear, facultyId, [], ct)) return Closed;
        var (rules, current) = await ReadRulesAsync(change.Connection, facultyId, academicYear, ct);
        if (version.Read != current) return Refusal.Outdated;
        if (await save(change, rules) is { } refusal) return refusal;
        await TouchAsync(change, facultyId, academicYear);
        try
        {
            foreach (var follower in followers) await follower.ApplyAsync(change, facultyId, academicYear);
        }
        catch (PostgresException problem) when (problem.SqlState == PostgresErrorCodes.NumericValueOutOfRange)
        {
            return new(400, "Hệ số quá lớn: có lớp học phần vượt 9.999,99 giờ. Hãy kiểm tra lại các hệ số giảng dạy.");
        }
        await change.CommitAsync();
        return null;
    }

    private static async Task<(List<FacultyRule> Rules, DateTimeOffset? Version)> ReadRulesAsync(NpgsqlConnection connection, Guid facultyId,
        short academicYear, CancellationToken ct)
    {
        await using var command = new NpgsqlCommand("""
            SELECT r.code,r.min_value,r.max_value,r.value,r.approved_at,approver.full_name,r.updated_at
            FROM faculty_rules r LEFT JOIN users approver ON approver.id=r.approved_by
            WHERE r.faculty_id=@faculty AND r.academic_year=@year ORDER BY r.code,r.min_value NULLS FIRST
            """, connection);
        AddPlace(command, facultyId, academicYear);
        var rows = await Sql.ReadAllAsync(command, reader => (
            Rule: new FacultyRule(new(reader.GetString(0), Sql.ReadValue<decimal>(reader, 1), Sql.ReadValue<decimal>(reader, 2), reader.GetDecimal(3)),
                Sql.ReadValue<DateTimeOffset>(reader, 4), Sql.ReadText(reader, 5)),
            UpdatedAt: reader.GetFieldValue<DateTimeOffset>(6)), ct);
        return ([.. rows.Select(row => row.Rule)], rows.Count == 0 ? null : rows.Max(row => row.UpdatedAt));
    }

    private static async Task<bool> HasYearAsync(Change change, short academicYear)
    {
        await using var command = change.CreateCommand("SELECT EXISTS (SELECT 1 FROM semesters WHERE academic_year=@year)");
        command.Parameters.AddWithValue("year", academicYear);
        return (bool)(await command.ExecuteScalarAsync(change.Ct))!;
    }

    private static async Task RemoveAsync(Change change, Guid facultyId, short academicYear, string[] codes)
    {
        await using var command = change.CreateCommand(
            "DELETE FROM faculty_rules WHERE faculty_id=@faculty AND academic_year=@year AND code=ANY(@codes)");
        AddPlace(command, facultyId, academicYear);
        command.Parameters.AddWithValue("codes", codes);
        await command.ExecuteNonQueryAsync(change.Ct);
    }

    private static async Task AddAsync(Change change, Guid facultyId, short academicYear, RuleValue rule)
    {
        await using var command = change.CreateCommand("""
            INSERT INTO faculty_rules (faculty_id,academic_year,kind,code,min_value,max_value,value)
            VALUES (@faculty,@year,@kind,@code,@min,@max,@value)
            """);
        AddPlace(command, facultyId, academicYear);
        command.Parameters.AddWithValue("kind", RuleCatalogue.Find(rule.Code)!.Kind);
        command.Parameters.AddWithValue("code", rule.Code);
        command.Parameters.AddWithValue("min", NpgsqlDbType.Numeric, (object?)rule.Min ?? DBNull.Value);
        command.Parameters.AddWithValue("max", NpgsqlDbType.Numeric, (object?)rule.Max ?? DBNull.Value);
        command.Parameters.AddWithValue("value", rule.Value);
        await command.ExecuteNonQueryAsync(change.Ct);
    }

    /// <summary>Every row counts for the version, because a number that was removed leaves no row behind.</summary>
    private static async Task TouchAsync(Change change, Guid facultyId, short academicYear)
    {
        await using var command = change.CreateCommand(
            "UPDATE faculty_rules SET updated_at=clock_timestamp() WHERE faculty_id=@faculty AND academic_year=@year");
        AddPlace(command, facultyId, academicYear);
        await command.ExecuteNonQueryAsync(change.Ct);
    }

    private static void AddPlace(NpgsqlCommand command, Guid facultyId, short academicYear)
    {
        command.Parameters.AddWithValue("faculty", facultyId);
        command.Parameters.AddWithValue("year", academicYear);
    }
}
