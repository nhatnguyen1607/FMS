using Fms.Shared.Infrastructure;
using Fms.Teaching.Interfaces;
using Fms.Teaching.Models;
using Npgsql;

namespace Fms.Teaching.Data;

internal sealed class LecturerTimetable : ILecturerTimetable
{
    private const string ApprovedPlan = $"p.status IN ('{PlanStatus.Approved}','{PlanStatus.Synced}')";

    /// <summary>One row for each class of @semester in the whole school.</summary>
    private const string Classes = $"""
        classes AS (
            SELECT r.class_code,r.course_id,r.sessions FROM received_sections r WHERE r.semester_id=@semester
            UNION ALL
            SELECT DISTINCT ON (s.class_code) s.class_code,s.course_id,({TeachingSql.Sessions})::jsonb
            FROM course_sections s JOIN teaching_plans p ON p.id=s.plan_id
            WHERE p.semester_id=@semester AND {ApprovedPlan} AND NOT EXISTS (
                SELECT 1 FROM received_sections r WHERE r.semester_id=p.semester_id AND r.class_code=s.class_code)
        )
        """;

    private const string WeeklySessions = """
        jsonb_to_recordset(x.sessions) AS w(weekday smallint, "firstPeriod" smallint, "lastPeriod" smallint, room text)
        """;

    private const string ClassColumns = $"""
        x.class_code,c.name,taught.ids,taught.names
        FROM classes x JOIN courses c ON c.id=x.course_id
        CROSS JOIN LATERAL (
            SELECT coalesce(array_agg(t.id ORDER BY t.id),ARRAY[]::uuid[]) AS ids,
                coalesce(array_agg(t.full_name ORDER BY t.id),ARRAY[]::text[]) AS names
            FROM (SELECT DISTINCT u.id,u.full_name FROM teaching_assignments a
                JOIN course_sections s ON s.id=a.section_id
                JOIN teaching_plans p ON p.id=s.plan_id
                JOIN users u ON u.id=a.lecturer_id
                WHERE s.class_code=x.class_code AND p.semester_id=@semester AND {ApprovedPlan}) t
        ) taught
        """;

    public async Task<IReadOnlyList<TaughtClass>> ReadAsync(NpgsqlConnection connection, NpgsqlTransaction transaction,
        Guid lecturerId, Guid semesterId, CancellationToken ct)
    {
        await using var command = new NpgsqlCommand($"""
            WITH {Classes}
            SELECT x.class_code,c.name,w.weekday,w."firstPeriod",w."lastPeriod",w.room
            FROM classes x JOIN courses c ON c.id=x.course_id
            LEFT JOIN LATERAL {WeeklySessions} ON true
            WHERE EXISTS (SELECT 1 FROM teaching_assignments a
                JOIN course_sections s ON s.id=a.section_id
                JOIN teaching_plans p ON p.id=s.plan_id
                WHERE a.lecturer_id=@lecturer AND s.class_code=x.class_code AND p.semester_id=@semester AND {ApprovedPlan})
            ORDER BY x.class_code,w.weekday,w."firstPeriod"
            """, connection, transaction);
        command.Parameters.AddWithValue("lecturer", lecturerId);
        command.Parameters.AddWithValue("semester", semesterId);
        var rows = await Sql.ReadAllAsync(command, row => (Code: row.GetString(0), Name: row.GetString(1),
            Session: row.IsDBNull(2) ? null : ReadSession(row, 2)), ct);
        return rows.GroupBy(row => (row.Code, row.Name))
            .Select(group => new TaughtClass(group.Key.Code, group.Key.Name, group.Select(row => row.Session).OfType<WeeklySession>().ToArray()))
            .ToArray();
    }

    public async Task<SchoolClass?> FindClassAsync(NpgsqlConnection connection, NpgsqlTransaction transaction,
        string classCode, Guid semesterId, CancellationToken ct)
    {
        await using var command = new NpgsqlCommand($"WITH {Classes} SELECT {ClassColumns} WHERE x.class_code=@class", connection, transaction);
        command.Parameters.AddWithValue("class", classCode);
        command.Parameters.AddWithValue("semester", semesterId);
        return (await Sql.ReadAllAsync(command, row => ReadClass(row, 0), ct)).SingleOrDefault();
    }

    public async Task<IReadOnlyList<SchoolSession>> FindSessionsAsync(NpgsqlConnection connection, NpgsqlTransaction transaction,
        Guid semesterId, int weekday, int firstPeriod, int lastPeriod, CancellationToken ct)
    {
        await using var command = new NpgsqlCommand($"""
            WITH {Classes}
            SELECT w.weekday,w."firstPeriod",w."lastPeriod",w.room,{ClassColumns}
            CROSS JOIN LATERAL {WeeklySessions}
            WHERE w.weekday=@weekday AND w."firstPeriod"<=@last AND w."lastPeriod">=@first
            ORDER BY w."firstPeriod",x.class_code
            """, connection, transaction);
        command.Parameters.AddWithValue("semester", semesterId);
        command.Parameters.AddWithValue("weekday", weekday);
        command.Parameters.AddWithValue("first", firstPeriod);
        command.Parameters.AddWithValue("last", lastPeriod);
        return await Sql.ReadAllAsync(command, row => new SchoolSession(ReadClass(row, 4), ReadSession(row, 0)), ct);
    }

    private static WeeklySession ReadSession(NpgsqlDataReader row, int first) =>
        new(row.GetInt16(first), row.GetInt16(first + 1), row.GetInt16(first + 2), row.GetString(first + 3));

    private static SchoolClass ReadClass(NpgsqlDataReader row, int first) => new(row.GetString(first), row.GetString(first + 1),
        [.. row.GetFieldValue<Guid[]>(first + 2).Zip(row.GetFieldValue<string[]>(first + 3), (id, name) => new ClassLecturer(id, name))]);
}
