using System.Text.Json;
using Fms.Shared.Interfaces;
using NpgsqlTypes;

namespace Fms.Teaching.Data;

/// <summary>
/// Replaces the received sections of every semester that was sent, then updates the plans of those semesters that can still be
/// edited. Submitted and approved plans stay as they are and show the difference.
/// </summary>
internal sealed class SectionReceiver(SectionUpdater updater)
{
    internal async Task ReceiveAsync(SchoolDelivery delivery, CancellationToken ct)
    {
        var semesters = await FindIdsAsync(delivery, "SELECT code,id FROM semesters WHERE code=ANY(@codes)",
            delivery.Data.Sections.Select(section => section.SemesterCode), ct);
        var courses = await FindIdsAsync(delivery, "SELECT code,id FROM courses WHERE code=ANY(@codes)",
            delivery.Data.Sections.Select(section => section.CourseCode), ct);
        var problems = new List<string>();
        foreach (var section in delivery.Data.Sections)
        {
            if (!semesters.ContainsKey(section.SemesterCode)) problems.Add($"{section.Origin}: không có học kỳ {section.SemesterCode}.");
            if (!courses.ContainsKey(section.CourseCode)) problems.Add($"{section.Origin}: không có học phần {section.CourseCode}.");
        }
        SchoolDataException.ThrowIfAny(problems);

        await ForgetAsync(delivery, [.. semesters.Values], ct);
        foreach (var section in delivery.Data.Sections)
            await SaveAsync(delivery, section, semesters[section.SemesterCode], courses[section.CourseCode], ct);
        foreach (var plan in await PlanLock.EditableAsync(delivery.Connection, delivery.Transaction, ct))
            await updater.UpdateAsync(delivery.Connection, delivery.Transaction, plan, Actor.System, ct);
    }

    private static async Task<Dictionary<string, Guid>> FindIdsAsync(SchoolDelivery delivery, string sql, IEnumerable<string> codes,
        CancellationToken ct)
    {
        await using var command = delivery.CreateCommand(sql);
        command.Parameters.AddWithValue("codes", codes.Distinct().ToArray());
        await using var reader = await command.ExecuteReaderAsync(ct);
        var ids = new Dictionary<string, Guid>();
        while (await reader.ReadAsync(ct)) ids.Add(reader.GetString(0), reader.GetGuid(1));
        return ids;
    }

    private static async Task ForgetAsync(SchoolDelivery delivery, Guid[] semesterIds, CancellationToken ct)
    {
        await using var command = delivery.CreateCommand("DELETE FROM received_sections WHERE semester_id=ANY(@semesters)");
        command.Parameters.AddWithValue("semesters", semesterIds);
        await command.ExecuteNonQueryAsync(ct);
    }

    private static async Task SaveAsync(SchoolDelivery delivery, SchoolSection section, Guid semesterId, Guid courseId, CancellationToken ct)
    {
        await using var command = delivery.CreateCommand("""
            INSERT INTO received_sections (semester_id, course_id, class_code, student_count, language, class_type, sessions)
            VALUES (@semester, @course, @code, @students, @language, @type, @sessions)
            """);
        command.Parameters.AddWithValue("semester", semesterId);
        command.Parameters.AddWithValue("course", courseId);
        command.Parameters.AddWithValue("code", section.ClassCode);
        command.Parameters.AddWithValue("students", section.StudentCount);
        command.Parameters.AddWithValue("language", section.Language);
        command.Parameters.AddWithValue("type", section.ClassType);
        command.Parameters.AddWithValue("sessions", NpgsqlDbType.Jsonb, JsonSerializer.Serialize(section.Sessions, JsonSerializerOptions.Web));
        await command.ExecuteNonQueryAsync(ct);
    }
}
