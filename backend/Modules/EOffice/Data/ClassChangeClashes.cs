using Fms.EOffice.Interfaces;
using Fms.EOffice.Models;
using Fms.Shared.Infrastructure;
using Fms.Teaching.Interfaces;
using Npgsql;

namespace Fms.EOffice.Data;

/// <summary>
/// Compares the new time of a class change with the whole school: the class, its lecturers and the room. The timetable and approved
/// changes are certain. Requests that still wait only give a warning, which never tells whose they are.
/// </summary>
internal sealed class ClassChangeClashes(ILecturerTimetable timetable, SchoolClassDay days, IEnumerable<IRoomBookings> roomBookings)
{
    internal async Task<ClashReport> FindAsync(NpgsqlConnection connection, NpgsqlTransaction transaction, Guid? id, ClassChange move,
        CancellationToken ct)
    {
        var moved = await timetable.FindClassAsync(connection, transaction, move.ClassCode, move.SemesterId, ct) ?? new(move.ClassCode, "", []);
        var day = await days.ReadAsync(connection, transaction, move.NewDate, move.NewFirstPeriod, move.NewLastPeriod, id, move, ct);
        var certain = day.Certain.SelectMany(booking => DescribeCertain(booking.Session, moved, move, booking.Semester == move.SemesterId)).ToList();
        var waiting = day.Waiting.SelectMany(booking => DescribeWaiting(booking.Session, moved, move, booking.Semester == move.SemesterId)).ToList();
        foreach (var source in roomBookings)
        {
            var bookings = await source.FindAsync(connection, transaction, move.NewDate, move.NewFirstPeriod, move.NewLastPeriod, ct);
            foreach (var booking in bookings)
            {
                if (RoomCode.IsSame(booking.Room, move.NewRoom))
                {
                    if (booking.Approved)
                        certain.Add($"Phòng {booking.Room} đã có lịch đặt phòng Lab ({VietnamDate.PeriodRange(move.NewDate, booking.FirstPeriod, booking.LastPeriod)}).");
                    else
                        waiting.Add($"Phòng {move.NewRoom} có lịch đặt phòng Lab đang chờ duyệt vào giờ này.");
                }
                if (moved.Lecturers.Any(lecturer => lecturer.Id == booking.BookedBy))
                    waiting.Add("Một giảng viên của lớp có lịch đặt phòng Lab vào giờ này.");
            }
        }
        return new([.. certain.Distinct()], [.. waiting.Distinct()]);
    }

    private static IEnumerable<string> DescribeCertain(DatedClass booking, SchoolClass moved, ClassChange move, bool sameSemester)
    {
        var time = VietnamDate.PeriodRange(move.NewDate, booking.FirstPeriod, booking.LastPeriod);
        var name = booking.Class.Title;
        if (sameSemester && booking.Class.ClassCode == moved.ClassCode) yield return $"Lớp {name} đã có buổi học tại phòng {booking.Room} ({time}).";
        else
            foreach (var lecturer in FindShared(booking.Class, moved))
                yield return $"Giảng viên {lecturer.Name} đã có lịch dạy lớp {name} tại phòng {booking.Room} ({time}).";
        if (RoomCode.IsSame(booking.Room, move.NewRoom)) yield return $"Phòng {booking.Room} đã có lớp {name} ({time}).";
    }

    private static IEnumerable<string> DescribeWaiting(DatedClass booking, SchoolClass moved, ClassChange move, bool sameSemester)
    {
        if (sameSemester && booking.Class.ClassCode == moved.ClassCode) yield return $"Lớp {moved.Title} còn một đơn khác đang chờ duyệt vào giờ này.";
        else
            foreach (var lecturer in FindShared(booking.Class, moved))
                yield return $"Giảng viên {lecturer.Name} có thể bận: một đơn đổi lịch khác đang chờ duyệt vào giờ này.";
        if (RoomCode.IsSame(booking.Room, move.NewRoom)) yield return $"Phòng {move.NewRoom} cũng được xin trong một đơn khác đang chờ duyệt vào giờ này.";
    }

    private static IEnumerable<ClassLecturer> FindShared(SchoolClass one, SchoolClass other) => one.Lecturers.Intersect(other.Lecturers);
}
