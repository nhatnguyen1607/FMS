using Fms.EOffice.Interfaces;
using Fms.EOffice.Models;
using Fms.Shared.Infrastructure;
using Fms.Teaching.Interfaces;
using Npgsql;

namespace Fms.EOffice.Data;

internal sealed class SchoolClassDay(ILecturerTimetable timetable) : IClassDay
{
    public Task HoldAsync(Change change, DateOnly day) => change.LockTextAsync($"request-day:{day:O}");

    internal sealed record ScheduledClass(Guid Semester, DatedClass Session);

    internal sealed record Schedule(IReadOnlyList<ScheduledClass> Certain, IReadOnlyList<ScheduledClass> Waiting);

    public async Task<ClassDay> ReadAsync(NpgsqlConnection connection, NpgsqlTransaction transaction, DateOnly day,
        int firstPeriod, int lastPeriod, CancellationToken ct)
    {
        var schedule = await ReadAsync(connection, transaction, day, firstPeriod, lastPeriod, null, null, ct);
        return new([.. schedule.Certain.Select(item => item.Session)], [.. schedule.Waiting.Select(item => item.Session)]);
    }

    internal async Task<Schedule> ReadAsync(NpgsqlConnection connection, NpgsqlTransaction transaction, DateOnly day,
        int firstPeriod, int lastPeriod, Guid? request, ClassChange? move, CancellationToken ct)
    {
        await using var semesters = new NpgsqlCommand("""
            SELECT id FROM semesters WHERE @day BETWEEN starts_on AND ends_on ORDER BY code
            """, connection, transaction);
        semesters.Parameters.AddWithValue("day", day);
        var terms = await Sql.ReadAllAsync(semesters, row => row.GetGuid(0), ct);
        await using var freed = new NpgsqlCommand("""
            SELECT c.semester_id,c.class_code,c.old_first_period FROM class_changes c JOIN requests r ON r.id=c.request_id
            WHERE r.status='APPROVED' AND c.old_date=@day
            """, connection, transaction);
        freed.Parameters.AddWithValue("day", day);
        var removed = (await Sql.ReadAllAsync(freed, row => (row.GetGuid(0), row.GetString(1), (int)row.GetInt16(2)), ct)).ToHashSet();
        if (move?.OldDate == day) removed.Add((move.SemesterId, move.ClassCode, move.OldFirstPeriod));

        var certain = new List<ScheduledClass>();
        foreach (var term in terms)
        {
            var sessions = await timetable.FindSessionsAsync(connection, transaction, term, VietnamDate.Weekday(day), firstPeriod, lastPeriod, ct);
            certain.AddRange(sessions.Where(item => !removed.Contains((term, item.Class.ClassCode, item.Session.FirstPeriod)))
                .Select(item => new ScheduledClass(term, new(item.Class, item.Session.Room, item.Session.FirstPeriod, item.Session.LastPeriod))));
        }

        await using var moved = new NpgsqlCommand("""
            SELECT c.class_code,c.semester_id,c.new_room,c.new_first_period,c.new_last_period,r.status
            FROM class_changes c JOIN requests r ON r.id=c.request_id
            WHERE r.status IN ('APPROVED','PENDING') AND r.id IS DISTINCT FROM @id AND c.new_date=@day
                AND c.new_first_period<=@last AND c.new_last_period>=@first
            ORDER BY c.new_first_period,c.class_code,c.request_id
            """, connection, transaction);
        Sql.AddId(moved, "id", request);
        moved.Parameters.AddWithValue("day", day);
        moved.Parameters.AddWithValue("first", firstPeriod);
        moved.Parameters.AddWithValue("last", lastPeriod);
        var rows = await Sql.ReadAllAsync(moved, row => (Code: row.GetString(0), Semester: row.GetGuid(1), Room: row.GetString(2),
            First: row.GetInt16(3), Last: row.GetInt16(4), Status: row.GetString(5)), ct);
        var waiting = new List<ScheduledClass>();
        foreach (var row in rows)
        {
            var taught = await timetable.FindClassAsync(connection, transaction, row.Code, row.Semester, ct) ?? new(row.Code, "", []);
            (row.Status == RequestStatus.Approved ? certain : waiting).Add(new(row.Semester, new(taught, row.Room, row.First, row.Last)));
        }
        return new(certain, waiting);
    }
}
