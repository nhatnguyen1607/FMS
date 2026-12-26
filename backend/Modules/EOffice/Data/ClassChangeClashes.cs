using System.Globalization;
using Fms.EOffice.Models;
using Fms.Shared.Infrastructure;
using Fms.Teaching.Interfaces;
using Npgsql;

namespace Fms.EOffice.Data;

/// <summary>
/// Compares the new time of a class change with the whole school: the class, its lecturers and the room. The timetable and approved
/// changes are certain. Requests that still wait only give a warning, which never tells whose they are.
/// Bookings of another kind, such as labs, are added to <see cref="FindCertainAsync"/>.
/// </summary>
internal sealed class ClassChangeClashes(ILecturerTimetable timetable)
{
    private sealed record Booking(SchoolClass Class, string Room, int First, int Last);

    internal async Task<ClashReport> FindAsync(NpgsqlConnection connection, NpgsqlTransaction transaction, Guid? id, ClassChange move,
        CancellationToken ct)
    {
        var moved = await timetable.FindClassAsync(move.ClassCode, move.SemesterId, ct) ?? new(move.ClassCode, "", []);
        var certain = await FindCertainAsync(connection, transaction, id, move, ct);
        var waiting = await FindNewTimesAsync(connection, transaction, id, move, RequestStatus.Pending, ct);
        return new(
            [.. certain.SelectMany(booking => DescribeCertain(booking, moved, move)).Distinct()],
            [.. waiting.SelectMany(booking => DescribeWaiting(booking, moved, move)).Distinct()]);
    }

    private async Task<List<Booking>> FindCertainAsync(NpgsqlConnection connection, NpgsqlTransaction transaction, Guid? id, ClassChange move,
        CancellationToken ct)
    {
        var sessions = await timetable.FindSessionsAsync(move.SemesterId, ClassChanges.Weekday(move.NewDate), move.NewFirstPeriod,
            move.NewLastPeriod, ct);
        var freed = await FindFreedAsync(connection, transaction, move, ct);
        if (move.OldDate == move.NewDate) freed.Add((move.ClassCode, move.OldFirstPeriod));
        var weekly = sessions
            .Where(item => !freed.Contains((item.Class.ClassCode, item.Session.FirstPeriod)))
            .Select(item => new Booking(item.Class, item.Session.Room, item.Session.FirstPeriod, item.Session.LastPeriod));
        return [.. weekly, .. await FindNewTimesAsync(connection, transaction, id, move, RequestStatus.Approved, ct)];
    }

    /// <summary>The sessions that approved changes take away from the new day.</summary>
    private static async Task<HashSet<(string ClassCode, int FirstPeriod)>> FindFreedAsync(NpgsqlConnection connection,
        NpgsqlTransaction transaction, ClassChange move, CancellationToken ct)
    {
        await using var command = new NpgsqlCommand("""
            SELECT c.class_code,c.old_first_period FROM class_changes c JOIN requests r ON r.id=c.request_id
            WHERE r.status='APPROVED' AND c.old_date=@day AND c.semester_id=@semester
            """, connection, transaction);
        command.Parameters.AddWithValue("day", move.NewDate);
        command.Parameters.AddWithValue("semester", move.SemesterId);
        return [.. await Sql.ReadAllAsync(command, row => (row.GetString(0), (int)row.GetInt16(1)), ct)];
    }

    /// <summary>What other class changes with this status put at the new time.</summary>
    private async Task<List<Booking>> FindNewTimesAsync(NpgsqlConnection connection, NpgsqlTransaction transaction, Guid? id,
        ClassChange move, string status, CancellationToken ct)
    {
        await using var command = new NpgsqlCommand("""
            SELECT c.class_code,c.semester_id,c.new_room,c.new_first_period,c.new_last_period
            FROM class_changes c JOIN requests r ON r.id=c.request_id
            WHERE r.status=@status AND r.id IS DISTINCT FROM @id AND c.new_date=@day
                AND c.new_first_period<=@last AND c.new_last_period>=@first
            ORDER BY c.new_first_period,c.class_code
            """, connection, transaction);
        command.Parameters.AddWithValue("status", status);
        Sql.AddId(command, "id", id);
        command.Parameters.AddWithValue("day", move.NewDate);
        command.Parameters.AddWithValue("first", move.NewFirstPeriod);
        command.Parameters.AddWithValue("last", move.NewLastPeriod);
        var rows = await Sql.ReadAllAsync(command, row => (Class: row.GetString(0), Semester: row.GetGuid(1), Room: row.GetString(2),
            First: row.GetInt16(3), Last: row.GetInt16(4)), ct);
        var bookings = new List<Booking>();
        foreach (var row in rows)
        {
            var taught = await timetable.FindClassAsync(row.Class, row.Semester, ct) ?? new(row.Class, "", []);
            bookings.Add(new(taught, row.Room, row.First, row.Last));
        }
        return bookings;
    }

    private static IEnumerable<string> DescribeCertain(Booking booking, SchoolClass moved, ClassChange move)
    {
        var time = $"{move.NewDate.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture)}, tiết {booking.First}–{booking.Last}";
        var name = DescribeClass(booking.Class);
        if (booking.Class.ClassCode == moved.ClassCode) yield return $"Lớp {name} đã có buổi học tại phòng {booking.Room} ({time}).";
        else
            foreach (var lecturer in FindShared(booking.Class, moved))
                yield return $"Giảng viên {lecturer.Name} đã có lịch dạy lớp {name} tại phòng {booking.Room} ({time}).";
        if (IsSameRoom(booking.Room, move.NewRoom)) yield return $"Phòng {booking.Room} đã có lớp {name} ({time}).";
    }

    private static IEnumerable<string> DescribeWaiting(Booking booking, SchoolClass moved, ClassChange move)
    {
        if (booking.Class.ClassCode == moved.ClassCode) yield return $"Lớp {DescribeClass(moved)} còn một đơn khác đang chờ duyệt vào giờ này.";
        else
            foreach (var lecturer in FindShared(booking.Class, moved))
                yield return $"Giảng viên {lecturer.Name} có thể bận: một đơn đổi lịch khác đang chờ duyệt vào giờ này.";
        if (IsSameRoom(booking.Room, move.NewRoom)) yield return $"Phòng {move.NewRoom} cũng được xin trong một đơn khác đang chờ duyệt vào giờ này.";
    }

    private static IEnumerable<ClassLecturer> FindShared(SchoolClass one, SchoolClass other) => one.Lecturers.Intersect(other.Lecturers);

    private static string DescribeClass(SchoolClass item) => item.CourseName == "" ? item.ClassCode : $"{item.CourseName} ({item.ClassCode})";

    /// <summary>People type the room, so "a101" and "A 101" are the room A101.</summary>
    private static bool IsSameRoom(string one, string other) =>
        string.Equals(one.Replace(" ", ""), other.Replace(" ", ""), StringComparison.OrdinalIgnoreCase);
}
