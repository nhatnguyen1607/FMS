using Fms.Labs.Models;
using Fms.Shared.Http;
using Fms.Shared.Infrastructure;
using Fms.Shared.Interfaces;
using Npgsql;
using static Fms.Labs.Data.LabChanges;

namespace Fms.Labs.Data;

internal sealed class EquipmentChanges(LabChanges changes)
{
    private const string Table = "lab_equipment";
    private static readonly Refusal Duplicate = new(409, "Mã thiết bị này đã có.");
    private static readonly Refusal Invalid = new(400, "Kiểm tra mã, tên, số lượng và tình trạng thiết bị.");

    internal sealed record Equipment(Guid Id, Guid RoomId, Guid Faculty, string Code, string Name, int Quantity, string Condition, DateTimeOffset Version)
    {
        internal object Values => new { RoomId, Code, Name, Quantity, Condition };
    }

    internal static Task<Equipment?> LockAsync(Change change, LabScope scope, Guid id) =>
        FindAsync(change, scope, id, $"""
            SELECT e.id,r.id,r.faculty_id,e.code,e.name,e.quantity,e.condition,e.updated_at
            FROM lab_equipment e JOIN lab_rooms r ON r.id=e.room_id WHERE e.id=@id AND {LabScope.Rooms} FOR UPDATE OF e
            """, row => new Equipment(row.GetGuid(0), row.GetGuid(1), row.GetGuid(2), row.GetString(3), row.GetString(4), row.GetInt32(5),
                row.GetString(6), row.GetFieldValue<DateTimeOffset>(7)));

    internal async Task<(Guid? Id, Refusal? Refusal)> CreateAsync(Guid room, EquipmentInput input, LabScope scope, Actor actor, CancellationToken ct)
    {
        await using var change = await changes.StartAsync(actor, ct);
        if (await RoomChanges.LockAsync(change, scope, room) is null) return (null, LabRules.Missing);
        var (code, name) = Clean(input);
        if (!Valid(code, name, input)) return (null, Invalid);

        var id = Guid.NewGuid();
        try
        {
            await ExecuteAsync(change, """
                INSERT INTO lab_equipment (id,room_id,code,name,quantity,condition) VALUES (@id,@room,@code,@name,@quantity,@condition)
                """, id, ("room", room), ("code", code!), ("name", name!), ("quantity", input.Quantity), ("condition", input.Condition!));
            await change.RecordAsync("lab_equipment.created", Table, id, null, new { roomId = room, code, name, input.Quantity, input.Condition });
            await change.CommitAsync();
            return (id, null);
        }
        catch (PostgresException error) when (error.ConstraintName == "lab_equipment_code")
        {
            return (null, Duplicate);
        }
    }

    internal async Task<Refusal?> EditAsync(Guid id, EquipmentInput input, LabScope scope, Actor actor, CancellationToken ct)
    {
        await using var change = await changes.StartAsync(actor, ct);
        var equipment = await LockAsync(change, scope, id);
        if (equipment is null) return LabRules.Missing;
        if (new VersionCheck(input.Version).Check(equipment.Version) is { } stale) return stale;
        var (code, name) = Clean(input);
        if (!Valid(code, name, input)) return Invalid;

        try
        {
            await ExecuteAsync(change, """
                UPDATE lab_equipment SET code=@code,name=@name,quantity=@quantity,condition=@condition,updated_at=clock_timestamp()
                WHERE id=@id
                """, id, ("code", code!), ("name", name!), ("quantity", input.Quantity), ("condition", input.Condition!));
            var next = equipment with { Code = code!, Name = name!, Quantity = input.Quantity, Condition = input.Condition! };
            await change.RecordAsync("lab_equipment.edited", Table, id, equipment.Values, next.Values);
            await change.CommitAsync();
            return null;
        }
        catch (PostgresException error) when (error.ConstraintName == "lab_equipment_code")
        {
            return Duplicate;
        }
    }

    internal async Task<Refusal?> DeleteAsync(Guid id, VersionCheck version, LabScope scope, Actor actor, CancellationToken ct)
    {
        await using var change = await changes.StartAsync(actor, ct);
        var equipment = await LockAsync(change, scope, id);
        if (equipment is null) return LabRules.Missing;
        if (version.Check(equipment.Version) is { } stale) return stale;
        await using var reports = change.CreateCommand("SELECT EXISTS (SELECT 1 FROM equipment_reports WHERE equipment_id=@id)");
        reports.Parameters.AddWithValue("id", id);
        if ((bool)(await reports.ExecuteScalarAsync(ct))!) return new(409, "Thiết bị đã có phiếu báo hỏng nên không xóa được.");

        await ExecuteAsync(change, "DELETE FROM lab_equipment WHERE id=@id", id);
        await change.RecordAsync("lab_equipment.deleted", Table, id, equipment.Values, null);
        await change.CommitAsync();
        return null;
    }

    private static (string? Code, string? Name) Clean(EquipmentInput input) => (InputText.Trim(input.Code), InputText.Trim(input.Name));

    private static bool Valid(string? code, string? name, EquipmentInput input) =>
        InputText.HasLength(code, 1, 50) && InputText.HasLength(name, 2, 150) && input.Quantity >= 1 && LabRules.IsCondition(input.Condition);
}
