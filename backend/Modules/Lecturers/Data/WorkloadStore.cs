using Fms.Lecturers.Interfaces;
using Fms.Lecturers.Models;
using Fms.Shared.Http;
using Fms.Shared.Infrastructure;
using Fms.Shared.Interfaces;
using Npgsql;

namespace Fms.Lecturers.Data;

/// <summary>Closes the year of a faculty for good. Callers check the role first.</summary>
internal sealed class WorkloadStore(NpgsqlDataSource database, WorkloadReader reader, IAuditLog audit, INotificationSender notifications)
{
    private const string Table = "lecturer_workloads";

    internal async Task<Refusal?> CloseAsync(Guid facultyId, short academicYear, Actor actor, CancellationToken ct)
    {
        await using var change = await Change.StartAsync(database, actor, audit, notifications, ct);
        await ClosedYears.LockAsync(change, academicYear);
        if (await ClosedYears.FindAsync(change.Connection, academicYear, facultyId, [], ct)) return new(409, IClosedYears.Problem);

        var workloads = await reader.ReadFacultyAsync(change.Connection, facultyId, academicYear, ct);
        var (problems, _) = await reader.FindProblemsAsync(change.Connection, facultyId, academicYear, workloads, ct);
        if (problems.Count > 0) return new(409, $"Chưa chốt được năm học. {string.Join(" ", problems)}");

        foreach (var workload in workloads)
        {
            var id = await SaveAsync(change, facultyId, academicYear, workload);
            await change.RecordAsync("workload.closed", Table, id, null, new { academicYear, facultyId, numbers = WorkloadNumbers.From(workload) });
            await change.NotifyAsync("workload.closed", Table, id, [workload.Person.Id]);
        }
        await change.CommitAsync();
        return null;
    }

    private static async Task<Guid> SaveAsync(Change change, Guid facultyId, short academicYear, Workload workload)
    {
        await using var command = change.CreateCommand("""
            UPDATE lecturer_workloads SET teaching_quota=@teaching_quota, research_quota=@research_quota, reduction_hours=@reduction,
                teaching_hours=@teaching, thesis_hours=@thesis, research_hours=@research, overtime_hours=@overtime,
                approved_by=@person, approved_at=now(), faculty_id=@faculty, updated_at=now()
            WHERE user_id=@lecturer AND academic_year=@year RETURNING id
            """);
        command.Parameters.AddWithValue("lecturer", workload.Person.Id);
        command.Parameters.AddWithValue("year", academicYear);
        command.Parameters.AddWithValue("faculty", facultyId);
        command.Parameters.AddWithValue("person", change.ActorId);
        command.Parameters.AddWithValue("teaching_quota", workload.Quota.Teaching!);
        command.Parameters.AddWithValue("research_quota", workload.Quota.Research!);
        command.Parameters.AddWithValue("reduction", workload.Quota.Reduction!);
        command.Parameters.AddWithValue("teaching", workload.Hours.Teaching!);
        command.Parameters.AddWithValue("thesis", workload.Hours.Thesis!);
        command.Parameters.AddWithValue("research", workload.Hours.Research!);
        command.Parameters.AddWithValue("overtime", workload.Overtime!);
        return (Guid)(await command.ExecuteScalarAsync(change.Ct))!;
    }
}
