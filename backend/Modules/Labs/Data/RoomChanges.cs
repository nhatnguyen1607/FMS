using Fms.EOffice.Interfaces;
using Fms.Labs.Models;
using Fms.Shared.Http;
using Fms.Shared.Infrastructure;
using Fms.Shared.Interfaces;
using Npgsql;
using static Fms.Labs.Data.LabChanges;

namespace Fms.Labs.Data;

internal sealed class RoomChanges(LabChanges changes)
{
    internal const string Table = "lab_rooms";
    private static readonly Refusal Duplicate = new(409, "Mã phòng này đã có.");
    private static readonly Refusal HasBookings = new(409, "Phòng còn lịch đặt từ hôm nay trở đi. Hãy hủy hoặc từ chối các lịch đó trước.");
    private static readonly Refusal InUse = new(409, "Phòng đã có thiết bị hoặc lịch đặt nên không xóa được. Hãy chuyển sang ngừng dùng.");

    internal sealed record Room(Guid Id, Guid FacultyId, string Code, string Name, int Capacity, bool InUse, DateTimeOffset Version)
    {
        internal object Values => new { Code, Name, Capacity, InUse };
    }

    internal static Task<Room?> LockAsync(Change change, LabScope scope, Guid id) =>
        FindAsync(change, scope, id, $"""
            SELECT r.id,r.faculty_id,r.code,r.name,r.capacity,r.in_use,r.updated_at
            FROM lab_rooms r WHERE r.id=@id AND {LabScope.Rooms} FOR UPDATE OF r
            """, row => new Room(row.GetGuid(0), row.GetGuid(1), row.GetString(2), row.GetString(3), row.GetInt32(4),
                row.GetBoolean(5), row.GetFieldValue<DateTimeOffset>(6)));

    internal async Task<(Guid? Id, Refusal? Refusal)> CreateAsync(RoomInput input, Actor actor, CancellationToken ct)
    {
        await using var change = await changes.StartAsync(actor, ct);
        var code = InputText.Trim(input.Code);
        var name = InputText.Trim(input.Name);
        if (!InputText.HasLength(code, 1, 50) || !Valid(name, input.Capacity))
            return (null, Invalid);
        await change.LockTextAsync("lab-room-code");
        await using var used = change.CreateCommand("SELECT code FROM lab_rooms");
        if ((await Sql.ReadAllAsync(used, row => row.GetString(0), ct)).Any(existing => RoomCode.IsSame(existing, code!)))
            return (null, Duplicate);
        await using var command = change.CreateCommand("""
            INSERT INTO lab_rooms (faculty_id,code,name,capacity,in_use)
            SELECT id,@code,@name,@capacity,@inUse FROM faculties WHERE id=@faculty RETURNING id
            """);
        command.Parameters.AddWithValue("faculty", input.FacultyId);
        command.Parameters.AddWithValue("code", code!);
        command.Parameters.AddWithValue("name", name!);
        command.Parameters.AddWithValue("capacity", input.Capacity);
        command.Parameters.AddWithValue("inUse", input.InUse);
        if (await command.ExecuteScalarAsync(ct) is not Guid id) return (null, LabRules.Missing);
        await change.RecordAsync("lab_room.created", Table, id, null, new { code, name, input.Capacity, input.InUse, input.FacultyId });
        await change.CommitAsync();
        return (id, null);
    }

    internal async Task<Refusal?> EditAsync(Guid id, RoomInput input, LabScope scope, Actor actor, CancellationToken ct)
    {
        await using var change = await changes.StartAsync(actor, ct);
        var room = await LockAsync(change, scope, id);
        if (room is null) return LabRules.Missing;
        if (new VersionCheck(input.Version).Check(room.Version) is { } stale) return stale;
        var name = InputText.Trim(input.Name);
        if (!Valid(name, input.Capacity)) return Invalid;
        if ((input.Code is not null && InputText.Trim(input.Code) != room.Code)
            || (input.FacultyId != Guid.Empty && input.FacultyId != room.FacultyId))
            return new(400, "Không thể đổi mã phòng hoặc Khoa của phòng.");
        if (input.Capacity < room.Capacity)
        {
            await using var command = change.CreateCommand($"""
                SELECT count(*), max(people_count) FROM lab_bookings
                WHERE room_id=@id AND status IN ('PENDING','APPROVED') AND used_on>={VietnamDate.Today}
                    AND people_count>@capacity
                """);
            command.Parameters.AddWithValue("id", id);
            command.Parameters.AddWithValue("capacity", input.Capacity);
            await using var reader = await command.ExecuteReaderAsync(ct);
            await reader.ReadAsync(ct);
            if (reader.GetInt64(0) is > 0 and var count)
                return new(409, $"Có {count} lịch đặt vượt sức chứa mới, đông nhất là {reader.GetInt32(1)} người.");
        }
        if (room.InUse && !input.InUse && await HasAsync(change, id, $"""
            SELECT EXISTS (SELECT 1 FROM lab_bookings WHERE room_id=@id
                AND status IN ('PENDING','APPROVED') AND used_on>={VietnamDate.Today})
            """)) return HasBookings;

        await ExecuteAsync(change, """
            UPDATE lab_rooms SET name=@name,capacity=@capacity,in_use=@inUse,updated_at=clock_timestamp() WHERE id=@id
            """, id, ("name", name!), ("capacity", input.Capacity), ("inUse", input.InUse));
        var next = room with { Name = name!, Capacity = input.Capacity, InUse = input.InUse };
        await change.RecordAsync("lab_room.edited", Table, id, room.Values, next.Values);
        await change.CommitAsync();
        return null;
    }

    internal async Task<Refusal?> DeleteAsync(Guid id, VersionCheck version, LabScope scope, Actor actor, CancellationToken ct)
    {
        await using var change = await changes.StartAsync(actor, ct);
        var room = await LockAsync(change, scope, id);
        if (room is null) return LabRules.Missing;
        if (version.Check(room.Version) is { } stale) return stale;
        if (await HasAsync(change, id, """
            SELECT EXISTS (SELECT 1 FROM lab_equipment WHERE room_id=@id)
                OR EXISTS (SELECT 1 FROM lab_bookings WHERE room_id=@id)
            """)) return InUse;
        await ExecuteAsync(change, "DELETE FROM lab_rooms WHERE id=@id", id);
        await change.RecordAsync("lab_room.deleted", Table, id, room.Values, null);
        await change.CommitAsync();
        return null;
    }

    private static readonly Refusal Invalid = new(400, "Mã phòng cần từ 1 đến 50 ký tự, tên phòng từ 2 đến 150 ký tự và sức chứa ít nhất 1.");

    private static bool Valid(string? name, int capacity) => InputText.HasLength(name, 2, 150) && capacity >= 1;

    private static async Task<bool> HasAsync(Change change, Guid id, string sql)
    {
        await using var command = change.CreateCommand(sql);
        command.Parameters.AddWithValue("id", id);
        return (bool)(await command.ExecuteScalarAsync(change.Ct))!;
    }
}
