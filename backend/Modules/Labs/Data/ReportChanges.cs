using Fms.Labs.Models;
using Fms.Shared.Http;
using Fms.Shared.Infrastructure;
using Fms.Shared.Interfaces;
using static Fms.Labs.Data.LabChanges;

namespace Fms.Labs.Data;

internal sealed class ReportChanges(LabChanges changes)
{
    private const string Table = "equipment_reports";

    private sealed record Report(Guid Equipment, Guid Author, string Status, string? Outcome, DateTimeOffset Version);

    internal async Task<(Guid? Id, Refusal? Refusal)> CreateAsync(ReportInput input, LabScope scope, Actor actor, CancellationToken ct)
    {
        await using var change = await changes.StartAsync(actor, ct);
        var equipment = await EquipmentChanges.LockAsync(change, scope, input.EquipmentId);
        if (equipment is null) return (null, LabRules.Missing);
        var description = InputText.Trim(input.Description);
        if (!InputText.HasLength(description, 2, 2000)) return (null, new(400, "Mô tả cần từ 2 đến 2000 ký tự."));

        var id = Guid.NewGuid();
        await ExecuteAsync(change, """
            INSERT INTO equipment_reports (id,equipment_id,reported_by,description) VALUES (@id,@equipment,@author,@description)
            """, id, ("equipment", equipment.Id), ("author", scope.Person), ("description", description!));
        await change.RecordAsync("equipment_report.created", Table, id, null, new { description, status = "NEW" });
        await change.NotifyAsync("equipment_report.created", Table, id, await change.FindPeopleAsync(Change.SecretariesOfFaculty, equipment.Faculty));
        await change.CommitAsync();
        return (id, null);
    }

    internal async Task<Refusal?> HandleAsync(Guid id, HandlingInput input, bool finish, LabScope scope, Actor actor, CancellationToken ct)
    {
        await using var change = await changes.StartAsync(actor, ct);
        var report = await FindAsync(change, scope, id, $"""
            SELECT p.equipment_id,p.reported_by,p.status,p.outcome,p.updated_at
            FROM equipment_reports p JOIN lab_equipment e ON e.id=p.equipment_id JOIN lab_rooms r ON r.id=e.room_id
            WHERE p.id=@id AND {LabScope.Reports} FOR UPDATE OF p
            """, row => new Report(row.GetGuid(0), row.GetGuid(1), row.GetString(2), Sql.ReadText(row, 3),
                row.GetFieldValue<DateTimeOffset>(4)));
        if (report is null) return LabRules.Missing;
        var equipment = (await EquipmentChanges.LockAsync(change, scope, report.Equipment))!;
        if (new VersionCheck(input.Version).Check(report.Version) is { } stale) return stale;
        if (finish ? !LabRules.MayFinish(report.Status) : !LabRules.MayStart(report.Status)) return LabRules.ReportState;
        if (!LabRules.IsCondition(input.Condition)) return new(400, "Hãy chọn tình trạng thiết bị.");
        var outcome = InputText.Trim(input.Outcome);
        if (finish && !InputText.HasLength(outcome, 2, 2000)) return new(400, "Kết quả xử lý cần từ 2 đến 2000 ký tự.");

        var status = finish ? "DONE" : "IN_PROGRESS";
        await using var update = change.CreateCommand("""
            UPDATE equipment_reports SET status=@status,handled_by=@handler,outcome=@outcome,updated_at=clock_timestamp() WHERE id=@id
            """);
        update.Parameters.AddWithValue("id", id);
        update.Parameters.AddWithValue("status", status);
        update.Parameters.AddWithValue("handler", scope.Person);
        Sql.AddText(update, "outcome", finish ? outcome : null);
        await update.ExecuteNonQueryAsync(ct);
        await ExecuteAsync(change, "UPDATE lab_equipment SET condition=@condition,updated_at=clock_timestamp() WHERE id=@id",
            equipment.Id, ("condition", input.Condition!));
        var action = finish ? "equipment_report.finished" : "equipment_report.started";
        await change.RecordAsync(action, Table, id, new { report.Status, report.Outcome, equipment.Condition },
            new { status, outcome = finish ? outcome : null, input.Condition });
        await change.NotifyAsync(action, Table, id, [report.Author]);
        await change.CommitAsync();
        return null;
    }
}
