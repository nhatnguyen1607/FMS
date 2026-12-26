using Fms.EOffice.Interfaces;
using Fms.Shared.Http;
using Fms.Shared.Infrastructure;
using Npgsql;

namespace Fms.Labs.Data;

internal sealed class LabClashes(IClassDay days) : IRoomBookings
{
    private sealed record Slot(Guid Id, RoomBooking Booking);

    internal sealed record Conflicts(IReadOnlyList<string> Certain, IReadOnlyList<string> Waiting)
    {
        internal Refusal? Refusal => Certain.Count == 0 ? null : new(409, string.Join(' ', Certain));
    }

    public async Task<IReadOnlyList<RoomBooking>> FindAsync(NpgsqlConnection connection, NpgsqlTransaction transaction, DateOnly day,
        int firstPeriod, int lastPeriod, CancellationToken ct) =>
        (await FindSlotsAsync(connection, transaction, day, firstPeriod, lastPeriod, ct)).Select(slot => slot.Booking).ToArray();

    internal async Task<Conflicts> CheckAsync(NpgsqlConnection connection, NpgsqlTransaction transaction, Guid? except, Guid author,
        string code, DateOnly day, int first, int last, CancellationToken ct)
    {
        var classes = await days.ReadAsync(connection, transaction, day, first, last, ct);
        var slots = (await FindSlotsAsync(connection, transaction, day, first, last, ct))
            .Where(slot => slot.Id != except).Select(slot => slot.Booking).ToArray();
        var certain = classes.Certain.Where(item => RoomCode.IsSame(item.Room, code)).Select(item =>
            $"Phòng {item.Room} đã có lớp {item.Class.Title} ({VietnamDate.PeriodRange(day, item.FirstPeriod, item.LastPeriod)}).").ToList();
        certain.AddRange(slots.Where(item => item.Approved && RoomCode.IsSame(item.Room, code)).Select(item =>
            $"Phòng {code} đã có lịch đặt được duyệt ({VietnamDate.PeriodRange(day, item.FirstPeriod, item.LastPeriod)})."));

        var waiting = new List<string>();
        if (classes.Waiting.Any(item => RoomCode.IsSame(item.Room, code)))
            waiting.Add($"Phòng {code} có một đơn đổi lịch đang chờ duyệt vào giờ này.");
        if (slots.Any(item => !item.Approved && RoomCode.IsSame(item.Room, code)))
            waiting.Add($"Phòng {code} có một lịch đặt đang chờ duyệt vào giờ này.");
        if (classes.Certain.Any(item => item.Class.Lecturers.Any(lecturer => lecturer.Id == author)))
            waiting.Add("Người đặt có lịch dạy vào giờ này.");
        if (slots.Any(item => item.BookedBy == author))
            waiting.Add("Người đặt có lịch đặt phòng khác vào giờ này.");
        return new([.. certain.Distinct()], waiting);
    }

    private static async Task<List<Slot>> FindSlotsAsync(NpgsqlConnection connection, NpgsqlTransaction transaction, DateOnly day,
        int first, int last, CancellationToken ct)
    {
        await using var command = new NpgsqlCommand("""
            SELECT b.id,r.code,b.booked_by,b.first_period,b.last_period,b.status='APPROVED'
            FROM lab_bookings b JOIN lab_rooms r ON r.id=b.room_id
            WHERE b.used_on=@day AND b.first_period<=@last AND b.last_period>=@first AND b.status IN ('PENDING','APPROVED')
            ORDER BY b.first_period,b.last_period,b.id
            """, connection, transaction);
        command.Parameters.AddWithValue("day", day);
        command.Parameters.AddWithValue("first", first);
        command.Parameters.AddWithValue("last", last);
        return await Sql.ReadAllAsync(command, row => new Slot(row.GetGuid(0),
            new(row.GetString(1), row.GetGuid(2), row.GetInt16(3), row.GetInt16(4), row.GetBoolean(5))), ct);
    }
}
