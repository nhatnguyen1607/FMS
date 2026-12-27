using System.Data;
using Fms.EOffice.Interfaces;
using Fms.Labs.Models;
using Fms.Shared.Infrastructure;
using Npgsql;

namespace Fms.Labs.Data;

internal sealed class RoomReader(NpgsqlDataSource database, LabPage lists, IClassDay days)
{
    /// <summary>A damage report counts until it is done, because the condition only changes once somebody handles it.</summary>
    private const string BrokenEquipment = """
        FROM lab_equipment e WHERE e.room_id=r.id AND (e.condition='BROKEN'
            OR EXISTS (SELECT 1 FROM equipment_reports p WHERE p.equipment_id=e.id AND p.status<>'DONE'))
        """;
    private const string Broken = $"EXISTS (SELECT 1 {BrokenEquipment})";
    private const string From = $"""
        FROM lab_rooms r JOIN faculties f ON f.id=r.faculty_id
        WHERE {LabScope.Rooms} AND (@facultyFilter IS NULL OR r.faculty_id=@facultyFilter)
            AND (@search IS NULL OR r.code ILIKE @search OR r.name ILIKE @search)
        """;
    private const string Filtered = $"(@inUse IS NULL OR r.in_use=@inUse) AND (NOT @broken OR {Broken})";
    private const string Item = $"""
        r.id,r.code,r.name,r.capacity,r.in_use,f.id,f.name,
        (SELECT count(*) FROM lab_equipment e WHERE e.room_id=r.id),
        (SELECT count(*) {BrokenEquipment}),
        (SELECT count(*) FROM equipment_reports p JOIN lab_equipment e ON e.id=p.equipment_id
            WHERE e.room_id=r.id AND p.status<>'DONE')
        """;

    internal Task<object> ListAsync(LabFilter filter, LabScope scope, CancellationToken ct) =>
        lists.ReadAsync(filter, scope, $"""
            SELECT count(*) FILTER (WHERE {Filtered}),count(*) FILTER (WHERE r.in_use),
                count(*) FILTER (WHERE NOT r.in_use),count(*) FILTER (WHERE {Broken}) {From}
            """, $"""
            SELECT {Item} {From} AND {Filtered} ORDER BY r.code,r.id LIMIT @size OFFSET @offset
            """, row => new { inUse = row.GetInt64(1), stopped = row.GetInt64(2), broken = row.GetInt64(3) }, ReadItem, ct);

    internal async Task<object> OptionsAsync(LabScope scope, CancellationToken ct)
    {
        await using var command = database.CreateCommand($"""
            SELECT r.id,r.code,r.name,r.capacity FROM lab_rooms r WHERE {LabScope.Rooms} AND r.in_use ORDER BY r.code,r.id
            """);
        scope.Add(command);
        return await Sql.ReadAllAsync(command, row => new
        {
            id = row.GetGuid(0), code = row.GetString(1), name = row.GetString(2),
            capacity = row.GetInt32(3)
        }, ct);
    }

    internal async Task<object?> DetailAsync(Guid id, LabScope scope, CancellationToken ct)
    {
        await using var connection = await database.OpenConnectionAsync(ct);
        await using var transaction = await connection.BeginTransactionAsync(IsolationLevel.RepeatableRead, ct);
        await using var command = new NpgsqlCommand($"""
            SELECT {Item},r.updated_at FROM lab_rooms r JOIN faculties f ON f.id=r.faculty_id WHERE r.id=@id AND {LabScope.Rooms}
            """, connection, transaction);
        scope.Add(command);
        command.Parameters.AddWithValue("id", id);
        var (room, version) = (await Sql.ReadAllAsync(command,
            row => (ReadItem(row), row.GetFieldValue<DateTimeOffset>(10)), ct)).SingleOrDefault();
        if (room is null) return null;

        await using var items = new NpgsqlCommand("""
            SELECT e.id,e.code,e.name,e.quantity,e.condition,
                (SELECT count(*) FROM equipment_reports p WHERE p.equipment_id=e.id AND p.status<>'DONE'),e.updated_at
            FROM lab_equipment e WHERE e.room_id=@id ORDER BY e.code,e.id
            """, connection, transaction);
        items.Parameters.AddWithValue("id", id);
        var equipment = await Sql.ReadAllAsync(items, row => new EquipmentItem(row.GetGuid(0), row.GetString(1), row.GetString(2),
            row.GetInt32(3), row.GetString(4), row.GetInt64(5), row.GetFieldValue<DateTimeOffset>(6)), ct);
        var actions = new { canManage = LabRules.CanManage(scope), canBook = room.InUse && LabRules.CanBook(scope), canReport = LabRules.CanReport(scope) };
        return new
        {
            room.Id, room.Code, room.Name, room.Capacity, room.InUse, room.Faculty, room.EquipmentCount, room.BrokenCount,
            room.OpenReports, version, equipment, actions
        };
    }

    internal async Task<object?> ScheduleAsync(Guid id, DateOnly? start, LabScope scope, CancellationToken ct)
    {
        await using var connection = await database.OpenConnectionAsync(ct);
        await using var transaction = await connection.BeginTransactionAsync(IsolationLevel.RepeatableRead, ct);
        await using var room = new NpgsqlCommand($"""
            SELECT r.code,{VietnamDate.Today} FROM lab_rooms r WHERE r.id=@id AND {LabScope.Rooms}
            """, connection, transaction);
        room.Parameters.AddWithValue("id", id);
        scope.Add(room);
        var (code, today) = (await Sql.ReadAllAsync(room, row => (row.GetString(0), row.GetFieldValue<DateOnly>(1)), ct)).SingleOrDefault();
        if (code is null) return null;
        var from = start ?? today.AddDays(1 - VietnamDate.Weekday(today));
        var to = from.AddDays(6);

        await using var bookings = new NpgsqlCommand($"""
            SELECT b.used_on,b.first_period,b.last_period,CASE WHEN b.status='APPROVED' THEN 'BOOKING' ELSE 'WAITING' END,
                CASE WHEN b.status='APPROVED' AND {LabScope.Bookings} THEN b.purpose END
            FROM lab_bookings b JOIN lab_rooms r ON r.id=b.room_id
            WHERE r.id=@id AND b.used_on BETWEEN @from AND @to AND b.status IN ('APPROVED','PENDING')
            """, connection, transaction);
        scope.Add(bookings);
        bookings.Parameters.AddWithValue("id", id);
        bookings.Parameters.AddWithValue("from", from);
        bookings.Parameters.AddWithValue("to", to);
        var slots = await Sql.ReadAllAsync(bookings, row => new ScheduleEntry(row.GetFieldValue<DateOnly>(0), row.GetInt16(1),
            row.GetInt16(2), row.GetString(3), Sql.ReadText(row, 4)), ct);

        for (var offset = 0; offset < 7; offset++)
        {
            var day = from.AddDays(offset);
            var timetable = await days.ReadAsync(connection, transaction, day, 1, 20, ct);
            slots.AddRange(timetable.Certain.Where(item => RoomCode.IsSame(item.Room, code))
                .Select(item => new ScheduleEntry(day, item.FirstPeriod, item.LastPeriod, "CLASS", item.Class.Title)));
            slots.AddRange(timetable.Waiting.Where(item => RoomCode.IsSame(item.Room, code))
                .Select(item => new ScheduleEntry(day, item.FirstPeriod, item.LastPeriod, "WAITING", null)));
        }

        return new
        {
            from, to, entries = slots.OrderBy(item => item.Day).ThenBy(item => item.FirstPeriod).ThenBy(item => item.LastPeriod)
            .ThenBy(item => item.Kind, StringComparer.Ordinal).ThenBy(item => item.Title, StringComparer.Ordinal)
        };
    }

    private static RoomItem ReadItem(NpgsqlDataReader row) => new(row.GetGuid(0), row.GetString(1), row.GetString(2), row.GetInt32(3),
        row.GetBoolean(4), new(row.GetGuid(5), row.GetString(6)), row.GetInt64(7), row.GetInt64(8), row.GetInt64(9));
}
