using Fms.Lecturers.Models;
using Fms.Shared.Infrastructure;
using Fms.Shared.Interfaces;

namespace Fms.Lecturers.Data;

/// <summary>Saves the quotas that the personnel office sent. A year that is closed keeps the quotas it was closed with.</summary>
internal sealed class QuotaReceiver(IAuditLog audit)
{
    internal async Task ReceiveAsync(SchoolDelivery delivery, CancellationToken ct)
    {
        var problems = new List<string>();
        foreach (var quota in delivery.Data.Quotas) await SaveAsync(delivery, quota, problems, ct);
        SchoolDataException.ThrowIfAny(problems);
    }

    private async Task SaveAsync(SchoolDelivery delivery, SchoolQuota sent, List<string> problems, CancellationToken ct)
    {
        await using var find = delivery.CreateCommand("""
            SELECT u.id,w.id,w.teaching_quota,w.research_quota,w.reduction_hours,w.approved_at IS NOT NULL
            FROM users u LEFT JOIN lecturer_workloads w ON w.user_id=u.id AND w.academic_year=@year WHERE u.staff_code=@code
            """);
        find.Parameters.AddWithValue("code", sent.StaffCode);
        find.Parameters.AddWithValue("year", sent.AcademicYear);
        var found = await Sql.ReadAllAsync(find, reader => (UserId: reader.GetGuid(0),
            Old: reader.IsDBNull(1) ? null : new Quota(Sql.ReadValue<decimal>(reader, 2), Sql.ReadValue<decimal>(reader, 3), Sql.ReadValue<decimal>(reader, 4)),
            IsClosed: reader.GetBoolean(5)), ct);
        if (found.Count == 0)
        {
            problems.Add($"{sent.Origin}: không có giảng viên mang mã {sent.StaffCode}.");
            return;
        }

        var (userId, old, isClosed) = found.Single();
        var quota = new Quota(sent.TeachingQuota, sent.ResearchQuota, sent.ReductionHours);
        if (isClosed || old == quota) return;

        await using var save = delivery.CreateCommand("""
            INSERT INTO lecturer_workloads (user_id,academic_year,teaching_quota,research_quota,reduction_hours)
            VALUES (@user,@year,@teaching,@research,@reduction)
            ON CONFLICT (user_id,academic_year) DO UPDATE SET teaching_quota=EXCLUDED.teaching_quota,
                research_quota=EXCLUDED.research_quota, reduction_hours=EXCLUDED.reduction_hours, updated_at=now()
            RETURNING id
            """);
        save.Parameters.AddWithValue("user", userId);
        save.Parameters.AddWithValue("year", sent.AcademicYear);
        save.Parameters.AddWithValue("teaching", sent.TeachingQuota);
        save.Parameters.AddWithValue("research", sent.ResearchQuota);
        save.Parameters.AddWithValue("reduction", sent.ReductionHours);
        var id = (Guid)(await save.ExecuteScalarAsync(ct))!;
        await audit.RecordAsync(delivery.Connection, delivery.Transaction,
            new(Actor.System, "workload.quota_received", "lecturer_workloads", id, old, quota), ct);
    }
}
