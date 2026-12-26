using Fms.Shared.Infrastructure;
using Fms.Teaching.Interfaces;
using Fms.Teaching.Models;
using Npgsql;

namespace Fms.Teaching.Data;

internal sealed class LecturerTimetable(NpgsqlDataSource database) : ILecturerTimetable
{
    private const string ApprovedPlan = $"p.status IN ('{PlanStatus.Approved}','{PlanStatus.Synced}')";

    public async Task<IReadOnlyList<TaughtClass>> ReadAsync(Guid lecturerId, Guid semesterId, CancellationToken ct)
    {
        await using var command = database.CreateCommand($"""
            SELECT s.class_code,c.name,w.weekday,w.first_period,w.last_period,w.room
            FROM teaching_assignments a
            JOIN course_sections s ON s.id=a.section_id
            JOIN teaching_plans p ON p.id=s.plan_id
            JOIN courses c ON c.id=s.course_id
            LEFT JOIN section_sessions w ON w.section_id=s.id
            WHERE a.lecturer_id=@lecturer AND p.semester_id=@semester AND {ApprovedPlan}
            ORDER BY s.class_code,w.weekday,w.first_period
            """);
        command.Parameters.AddWithValue("lecturer", lecturerId);
        command.Parameters.AddWithValue("semester", semesterId);
        var rows = await Sql.ReadAllAsync(command, row => (Code: row.GetString(0), Name: row.GetString(1),
            Session: row.IsDBNull(2) ? null : new WeeklySession(row.GetInt16(2), row.GetInt16(3), row.GetInt16(4), row.GetString(5))), ct);
        return rows.GroupBy(row => (row.Code, row.Name))
            .Select(group => new TaughtClass(group.Key.Code, group.Key.Name, group.Select(row => row.Session).OfType<WeeklySession>().ToArray()))
            .ToArray();
    }

    public async Task<IReadOnlyList<ClassLecturer>> FindLecturersAsync(string classCode, Guid semesterId, CancellationToken ct)
    {
        await using var command = database.CreateCommand($"""
            SELECT DISTINCT u.id,u.full_name
            FROM teaching_assignments a
            JOIN course_sections s ON s.id=a.section_id
            JOIN teaching_plans p ON p.id=s.plan_id
            JOIN users u ON u.id=a.lecturer_id
            WHERE s.class_code=@class AND p.semester_id=@semester AND {ApprovedPlan}
            ORDER BY u.id
            """);
        command.Parameters.AddWithValue("class", classCode);
        command.Parameters.AddWithValue("semester", semesterId);
        return await Sql.ReadAllAsync(command, row => new ClassLecturer(row.GetGuid(0), row.GetString(1)), ct);
    }
}
