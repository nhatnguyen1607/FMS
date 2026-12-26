using Fms.EOffice.Models;
using Fms.Shared.Infrastructure;
using Fms.Teaching.Interfaces;
using Npgsql;

namespace Fms.EOffice.Data;

internal sealed record Period(DateOnly StartsOn, DateOnly EndsOn);
internal sealed record OtherAbsence(Guid Id, string Code, string Kind, string Status, DateOnly StartsOn, DateOnly EndsOn);
internal sealed record MissedClass(string ClassCode, string CourseName, DateOnly Day, int FirstPeriod, int LastPeriod, string Room);

/// <summary>Things that the author and the approver should know. None of them stops the request.</summary>
internal sealed record Absence(bool StartsInPast, IReadOnlyList<OtherAbsence> Others, IReadOnlyList<MissedClass> Classes, int ClassCount);

/// <summary>What the days of a leave or travel request meet: other requests of the same person and the classes they teach.</summary>
internal sealed class AbsenceReader(ILecturerTimetable timetable)
{
    /// <summary>A leave of a whole semester would fill the screen. The count tells about the rest.</summary>
    private const int ShownClasses = 20;

    internal async Task<Absence> FindAsync(NpgsqlConnection connection, NpgsqlTransaction transaction, Guid author, Guid? request,
        Period days, CancellationToken ct)
    {
        var classes = await FindClassesAsync(connection, transaction, author, days, ct);
        return new(await StartsInPastAsync(connection, transaction, request, days, ct),
            await FindOthersAsync(connection, transaction, author, request, days, ct), [.. classes.Take(ShownClasses)], classes.Count);
    }

    /// <summary>Compared with the day the request was sent, so that a request does not look late because it waited.</summary>
    private static async Task<bool> StartsInPastAsync(NpgsqlConnection connection, NpgsqlTransaction transaction, Guid? request, Period days, CancellationToken ct)
    {
        await using var command = new NpgsqlCommand($"""
            SELECT @start < (coalesce((SELECT min(received_at) FROM request_steps WHERE request_id=@id),now()) AT TIME ZONE {VietnamDate.Zone})::date
            """, connection, transaction);
        command.Parameters.AddWithValue("start", days.StartsOn);
        Sql.AddId(command, "id", request);
        return (bool)(await command.ExecuteScalarAsync(ct))!;
    }

    private static async Task<List<OtherAbsence>> FindOthersAsync(NpgsqlConnection connection, NpgsqlTransaction transaction, Guid author,
        Guid? request, Period days, CancellationToken ct)
    {
        await using var command = new NpgsqlCommand("""
            SELECT id,code,kind,status,starts_on,ends_on FROM requests
            WHERE created_by=@author AND id IS DISTINCT FROM @id AND kind IN ('LEAVE','TRAVEL') AND status IN ('PENDING','APPROVED')
                AND starts_on<=@end AND ends_on>=@start
            ORDER BY starts_on,code
            """, connection, transaction);
        command.Parameters.AddWithValue("author", author);
        Sql.AddId(command, "id", request);
        Add(command, days);
        return await Sql.ReadAllAsync(command, row => new OtherAbsence(row.GetGuid(0), row.GetString(1), row.GetString(2), row.GetString(3),
            row.GetFieldValue<DateOnly>(4), row.GetFieldValue<DateOnly>(5)), ct);
    }

    private async Task<List<MissedClass>> FindClassesAsync(NpgsqlConnection connection, NpgsqlTransaction transaction, Guid author,
        Period days, CancellationToken ct)
    {
        await using var semesters = new NpgsqlCommand(
            "SELECT id,greatest(starts_on,@start),least(ends_on,@end) FROM semesters WHERE starts_on<=@end AND ends_on>=@start", connection, transaction);
        Add(semesters, days);
        var terms = await Sql.ReadAllAsync(semesters, row => (Id: row.GetGuid(0),
            Days: new Period(row.GetFieldValue<DateOnly>(1), row.GetFieldValue<DateOnly>(2))), ct);

        var missed = new List<MissedClass>();
        foreach (var term in terms)
        {
            var taught = await timetable.ReadAsync(connection, transaction, author, term.Id, ct);
            var moves = await FindMovesAsync(connection, transaction, term.Id, [.. taught.Select(item => item.ClassCode)], ct);
            var movedAway = moves.Select(move => (move.ClassCode, move.OldDate, (int)move.OldFirstPeriod)).ToHashSet();
            foreach (var item in taught)
            {
                foreach (var session in item.Sessions)
                    for (var day = FirstOn(term.Days.StartsOn, session.Weekday); day <= term.Days.EndsOn; day = day.AddDays(7))
                        if (!movedAway.Contains((item.ClassCode, day, session.FirstPeriod)))
                            missed.Add(new(item.ClassCode, item.CourseName, day, session.FirstPeriod, session.LastPeriod, session.Room));
                missed.AddRange(moves.Where(move => move.ClassCode == item.ClassCode && move.NewDate >= days.StartsOn && move.NewDate <= days.EndsOn)
                    .Select(move => new MissedClass(item.ClassCode, item.CourseName, move.NewDate, move.NewFirstPeriod, move.NewLastPeriod, move.NewRoom)));
            }
        }
        return [.. missed.OrderBy(item => item.Day).ThenBy(item => item.FirstPeriod).ThenBy(item => item.ClassCode, StringComparer.Ordinal)];
    }

    private static DateOnly FirstOn(DateOnly start, int weekday) => start.AddDays((weekday - VietnamDate.Weekday(start) + 7) % 7);

    private sealed record Moved(string ClassCode, DateOnly OldDate, short OldFirstPeriod, DateOnly NewDate, short NewFirstPeriod, short NewLastPeriod, string NewRoom);

    private static async Task<List<Moved>> FindMovesAsync(NpgsqlConnection connection, NpgsqlTransaction transaction, Guid semester,
        string[] classes, CancellationToken ct)
    {
        await using var command = new NpgsqlCommand("""
            SELECT c.class_code,c.old_date,c.old_first_period,c.new_date,c.new_first_period,c.new_last_period,c.new_room
            FROM class_changes c JOIN requests r ON r.id=c.request_id
            WHERE r.status='APPROVED' AND c.semester_id=@semester AND c.class_code=ANY(@classes)
            """, connection, transaction);
        command.Parameters.AddWithValue("semester", semester);
        command.Parameters.AddWithValue("classes", classes);
        return await Sql.ReadAllAsync(command, row => new Moved(row.GetString(0), row.GetFieldValue<DateOnly>(1), row.GetInt16(2),
            row.GetFieldValue<DateOnly>(3), row.GetInt16(4), row.GetInt16(5), row.GetString(6)), ct);
    }

    private static void Add(NpgsqlCommand command, Period days)
    {
        command.Parameters.AddWithValue("start", days.StartsOn);
        command.Parameters.AddWithValue("end", days.EndsOn);
    }
}
