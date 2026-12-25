using Fms.Shared.Infrastructure;
using Fms.Teaching.Interfaces;
using Fms.Teaching.Models;
using Npgsql;

namespace Fms.Teaching.Data;

internal sealed class TaughtCourses(NpgsqlDataSource database) : ITaughtCourses
{
    public async Task<IReadOnlyList<Guid>> ReadAsync(Guid lecturerId, CancellationToken ct)
    {
        await using var command = database.CreateCommand($"""
            SELECT DISTINCT s.course_id FROM teaching_assignments a JOIN course_sections s ON s.id=a.section_id JOIN teaching_plans p ON p.id=s.plan_id
            WHERE a.lecturer_id=@lecturer AND p.status IN ('{PlanStatus.Approved}','{PlanStatus.Synced}')
            """);
        command.Parameters.AddWithValue("lecturer", lecturerId);
        return await Sql.ReadAllAsync(command, reader => reader.GetGuid(0), ct);
    }
}
