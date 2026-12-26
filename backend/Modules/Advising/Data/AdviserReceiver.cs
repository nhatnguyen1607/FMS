using Fms.Shared.Infrastructure;
using Fms.Shared.Interfaces;
using NpgsqlTypes;

namespace Fms.Advising.Data;

internal sealed class AdviserReceiver(IAuditLog audit, INotificationSender notifications)
{
    private sealed record Period(Guid LecturerId, DateOnly StartsOn, DateOnly? EndsOn);

    internal async Task ReceiveAsync(SchoolDelivery delivery, List<string> problems, CancellationToken ct)
    {
        foreach (var group in delivery.Data.ClassAdvisers.GroupBy(row => row.ClassCode))
        {
            var incoming = new HashSet<Period>();
            var classId = await delivery.FindIdAsync("student_classes", group.Key, ct);
            var valid = classId is not null;
            foreach (var row in group)
            {
                if (classId is null) problems.Add($"{row.Origin}: không có lớp mang mã {row.ClassCode}.");
                var lecturer = await delivery.FindIdAsync("users", row.StaffCode, ct, "staff_code");
                if (lecturer is null)
                {
                    problems.Add($"{row.Origin}: không có giảng viên mang mã {row.StaffCode}.");
                    valid = false;
                }
                else incoming.Add(new(lecturer.Value, row.StartsOn, row.EndsOn));
            }
            if (valid) await ReplaceAsync(delivery, classId!.Value, incoming, ct);
        }
    }

    private async Task ReplaceAsync(SchoolDelivery delivery, Guid classId, HashSet<Period> incoming, CancellationToken ct)
    {
        await using var @lock = delivery.CreateCommand("SELECT id FROM student_classes WHERE id=@class FOR UPDATE");
        @lock.Parameters.AddWithValue("class", classId);
        await @lock.ExecuteScalarAsync(ct);

        await using var find = delivery.CreateCommand("""
            SELECT id, lecturer_id, starts_on, ends_on FROM class_advisers WHERE class_id=@class FOR UPDATE
            """);
        find.Parameters.AddWithValue("class", classId);
        var existing = await Sql.ReadAllAsync(find, r => (r.GetGuid(0),
            new Period(r.GetGuid(1), r.GetFieldValue<DateOnly>(2), Sql.ReadValue<DateOnly>(r, 3))), ct);

        foreach (var (id, period) in existing)
        {
            if (incoming.Remove(period)) continue;
            await using var remove = delivery.CreateCommand("DELETE FROM class_advisers WHERE id=@id");
            remove.Parameters.AddWithValue("id", id);
            await remove.ExecuteNonQueryAsync(ct);
            await RecordAsync(delivery, classId, "class_adviser.removed", period, null, ct);
        }
        foreach (var period in incoming)
        {
            await using var save = delivery.CreateCommand($"""
                INSERT INTO class_advisers (class_id, lecturer_id, starts_on, ends_on)
                VALUES (@class, @lecturer, @starts, @ends)
                RETURNING ends_on IS NULL OR ends_on >= {VietnamDate.Today}
                """);
            save.Parameters.AddWithValue("class", classId);
            save.Parameters.AddWithValue("lecturer", period.LecturerId);
            save.Parameters.AddWithValue("starts", period.StartsOn);
            save.Parameters.AddWithValue("ends", NpgsqlDbType.Date, (object?)period.EndsOn ?? DBNull.Value);
            var notify = await save.ExecuteScalarAsync(ct) is true;
            await RecordAsync(delivery, classId, "class_adviser.received", null, period, ct);
            if (notify)
                await notifications.SendAsync(delivery.Connection, delivery.Transaction,
                    new([period.LecturerId], "class_adviser.received", "student_classes", classId), ct);
        }
    }

    private Task RecordAsync(SchoolDelivery delivery, Guid id, string action, Period? old, Period? next, CancellationToken ct) =>
        audit.RecordAsync(delivery.Connection, delivery.Transaction,
            new(Actor.System, action, "student_classes", id, old, next), ct);
}
