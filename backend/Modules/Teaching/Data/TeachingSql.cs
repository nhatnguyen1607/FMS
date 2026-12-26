using System.Text.Json;
using Fms.Shared.Infrastructure;
using Fms.Teaching.Models;
using Npgsql;
using NpgsqlTypes;

namespace Fms.Teaching.Data;

/// <summary>Pieces of SQL that several stores share. Queries call the plan p, its department d and a person u.</summary>
internal static class TeachingSql
{
    internal const string PlanInScope = """
        (@scope_faculty IS NULL OR d.faculty_id=@scope_faculty) AND (@scope_department IS NULL OR d.id=@scope_department)
        """;

    /// <summary>The person belongs to the department of the plan or leads it.</summary>
    internal const string PersonInDepartment = """
        (u.department_id=p.department_id OR EXISTS (SELECT 1 FROM assignments held
            WHERE held.user_id=u.id AND held.department_id=p.department_id))
        """;

    internal const string Sessions = """
        coalesce((SELECT jsonb_agg(jsonb_build_object('weekday',ss.weekday,'firstPeriod',ss.first_period,
            'lastPeriod',ss.last_period,'room',ss.room) ORDER BY ss.weekday,ss.first_period)
            FROM section_sessions ss WHERE ss.section_id=s.id),'[]')::text
        """;

    /// <summary>The first session of each lecturer in @lecturers that meets a session of @section, in any department.</summary>
    private const string Clashes = """
        SELECT DISTINCT ON (a.lecturer_id) a.lecturer_id,other.class_code,course.name,busy.room,busy.weekday,busy.first_period,busy.last_period
        FROM teaching_assignments a
        JOIN course_sections other ON other.id=a.section_id
        JOIN courses course ON course.id=other.course_id
        JOIN teaching_plans p ON p.id=other.plan_id
        JOIN section_sessions busy ON busy.section_id=other.id
        JOIN section_sessions wanted ON wanted.section_id=@section AND wanted.weekday=busy.weekday
            AND wanted.first_period<=busy.last_period AND busy.first_period<=wanted.last_period
        WHERE a.lecturer_id=ANY(@lecturers) AND p.semester_id=@semester AND other.id<>@section
        ORDER BY a.lecturer_id,busy.weekday,busy.first_period
        """;

    internal static async Task<Dictionary<Guid, Clash>> FindClashesAsync(NpgsqlConnection connection, Guid sectionId, Guid semesterId,
        Guid[] lecturerIds, CancellationToken ct)
    {
        await using var command = new NpgsqlCommand(Clashes, connection);
        command.Parameters.AddWithValue("section", sectionId);
        command.Parameters.AddWithValue("semester", semesterId);
        command.Parameters.AddWithValue("lecturers", lecturerIds);
        return await ReadClashesAsync(command, ct);
    }

    /// <summary>
    /// Waits for other changes to the timetable of the lecturer, then looks for a clash. Plans of several departments share
    /// a lecturer, so the lock of the plan is not enough. It is always taken after that lock.
    /// </summary>
    internal static async Task<Refusal?> CheckTimetableAsync(NpgsqlConnection connection, NpgsqlTransaction transaction, Guid sectionId,
        Guid semesterId, Guid lecturerId, CancellationToken ct)
    {
        await LockTextAsync(connection, transaction, $"teaching/{semesterId}/lecturer/{lecturerId}", ct);
        var clashes = await FindClashesAsync(connection, sectionId, semesterId, [lecturerId], ct);
        return clashes.TryGetValue(lecturerId, out var clash)
            ? new(409, $"Giảng viên đã có lịch dạy lớp {clash.CourseName} ({clash.ClassCode}) tại phòng {clash.Room} " +
                $"({DescribeWeekday(clash.Weekday)}, tiết {clash.FirstPeriod}–{clash.LastPeriod}).")
            : null;
    }

    /// <summary>The first clash of each section of the plans with another section of its own lecturer.</summary>
    internal static async Task<Dictionary<Guid, Clash>> FindClashesAsync(NpgsqlConnection connection, Guid[] planIds, CancellationToken ct)
    {
        await using var command = new NpgsqlCommand("""
            SELECT DISTINCT ON (s.id) s.id,other.class_code,course.name,busy.room,busy.weekday,busy.first_period,busy.last_period
            FROM course_sections s
            JOIN teaching_plans p ON p.id=s.plan_id
            JOIN teaching_assignments own ON own.section_id=s.id
            JOIN teaching_assignments a ON a.lecturer_id=own.lecturer_id AND a.section_id<>s.id
            JOIN course_sections other ON other.id=a.section_id
            JOIN courses course ON course.id=other.course_id
            JOIN teaching_plans other_plan ON other_plan.id=other.plan_id AND other_plan.semester_id=p.semester_id
            JOIN section_sessions wanted ON wanted.section_id=s.id
            JOIN section_sessions busy ON busy.section_id=other.id AND busy.weekday=wanted.weekday
                AND wanted.first_period<=busy.last_period AND busy.first_period<=wanted.last_period
            WHERE s.plan_id=ANY(@plans)
            ORDER BY s.id,busy.weekday,busy.first_period
            """, connection);
        command.Parameters.AddWithValue("plans", planIds);
        return await ReadClashesAsync(command, ct);
    }

    private static async Task<Dictionary<Guid, Clash>> ReadClashesAsync(NpgsqlCommand command, CancellationToken ct)
    {
        await using var reader = await command.ExecuteReaderAsync(ct);
        var clashes = new Dictionary<Guid, Clash>();
        while (await reader.ReadAsync(ct))
            clashes.Add(reader.GetGuid(0), new(reader.GetString(1), reader.GetString(2), reader.GetString(3), reader.GetInt16(4),
                reader.GetInt16(5), reader.GetInt16(6)));
        return clashes;
    }

    private static async Task LockTextAsync(NpgsqlConnection connection, NpgsqlTransaction transaction, string text, CancellationToken ct)
    {
        await using var command = new NpgsqlCommand("SELECT pg_advisory_xact_lock(hashtextextended(@text, 0))", connection, transaction);
        command.Parameters.AddWithValue("text", text);
        await command.ExecuteNonQueryAsync(ct);
    }

    internal static void AddScope(NpgsqlCommand command, PlanScope scope)
    {
        AddId(command, "scope_faculty", scope.FacultyId);
        AddId(command, "scope_department", scope.DepartmentId);
    }

    internal static void AddId(NpgsqlCommand command, string name, Guid? id) =>
        command.Parameters.AddWithValue(name, NpgsqlDbType.Uuid, (object?)id ?? DBNull.Value);

    internal static Session[] ReadSessions(NpgsqlDataReader reader, int index) =>
        JsonSerializer.Deserialize<Session[]>(reader.GetString(index), JsonSerializerOptions.Web)!;

    internal static decimal? ReadNumber(NpgsqlDataReader reader, int index) => reader.IsDBNull(index) ? null : reader.GetDecimal(index);
    internal static string? ReadText(NpgsqlDataReader reader, int index) => reader.IsDBNull(index) ? null : reader.GetString(index);
    internal static Guid? ReadId(NpgsqlDataReader reader, int index) => reader.IsDBNull(index) ? null : reader.GetGuid(index);

    private static string DescribeWeekday(short weekday) => weekday == 7 ? "Chủ nhật" : $"Thứ {weekday + 1}";

    /// <summary>The people whose assignments match a condition of <see cref="Change"/> for one faculty or department.</summary>
    internal static async Task<List<Guid>> FindPeopleAsync(NpgsqlConnection connection, NpgsqlTransaction transaction, string recipients,
        Guid placeId, CancellationToken ct)
    {
        await using var command = new NpgsqlCommand($"SELECT DISTINCT user_id FROM assignments WHERE {recipients}", connection, transaction);
        command.Parameters.AddWithValue("place", placeId);
        await using var reader = await command.ExecuteReaderAsync(ct);
        var people = new List<Guid>();
        while (await reader.ReadAsync(ct)) people.Add(reader.GetGuid(0));
        return people;
    }
}
