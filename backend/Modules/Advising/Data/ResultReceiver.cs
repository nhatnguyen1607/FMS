using Fms.Advising.Models;
using Fms.Shared.Infrastructure;
using Fms.Shared.Interfaces;
using Npgsql;

namespace Fms.Advising.Data;

internal sealed class ResultReceiver(IAuditLog audit, INotificationSender notifications)
{
    internal async Task ReceiveAsync(SchoolDelivery delivery, List<string> problems, CancellationToken ct)
    {
        var results = new Dictionary<Guid, (int Added, int Changed)>();
        var summaries = new Dictionary<Guid, (int Added, int Changed)>();
        var warnings = new HashSet<(Guid Semester, Guid Student)>();
        foreach (var row in delivery.Data.CourseResults)
        {
            var keys = await FindAsync(delivery, row.Origin, row.SemesterCode, row.StudentCode, row.CourseCode, problems, ct);
            if (keys is not { } ids) continue;
            await using var save = Command(delivery, """
                INSERT INTO course_results (semester_id, student_id, course_id, class_code, score, passed)
                VALUES (@semester, @student, @course, @class, @score, @passed)
                ON CONFLICT (student_id, semester_id, course_id) DO UPDATE
                SET class_code=EXCLUDED.class_code, score=EXCLUDED.score, passed=EXCLUDED.passed, updated_at=now()
                WHERE (course_results.class_code, course_results.score, course_results.passed)
                    IS DISTINCT FROM (EXCLUDED.class_code, EXCLUDED.score, EXCLUDED.passed)
                RETURNING created_at=updated_at
                """, ids);
            save.Parameters.AddWithValue("course", ids.Course!.Value);
            save.Parameters.AddWithValue("class", row.ClassCode);
            save.Parameters.AddWithValue("score", row.Score);
            save.Parameters.AddWithValue("passed", row.Passed);
            Count(results, ids.Semester, await save.ExecuteScalarAsync(ct));
        }
        foreach (var row in delivery.Data.StudentSemesters)
        {
            var keys = await FindAsync(delivery, row.Origin, row.SemesterCode, row.StudentCode, null, problems, ct);
            if (keys is not { } ids) continue;
            await using var save = Command(delivery, """
                WITH previous AS (
                    SELECT warning_level FROM student_semesters WHERE semester_id=@semester AND student_id=@student
                )
                INSERT INTO student_semesters (semester_id, student_id, average_score, earned_credits, warning_level)
                VALUES (@semester, @student, @average, @credits, @warning)
                ON CONFLICT (student_id, semester_id) DO UPDATE
                SET average_score=EXCLUDED.average_score, earned_credits=EXCLUDED.earned_credits,
                    warning_level=EXCLUDED.warning_level, updated_at=now()
                WHERE (student_semesters.average_score, student_semesters.earned_credits, student_semesters.warning_level)
                    IS DISTINCT FROM (EXCLUDED.average_score, EXCLUDED.earned_credits, EXCLUDED.warning_level)
                RETURNING created_at=updated_at,
                    warning_level>0 AND warning_level IS DISTINCT FROM (SELECT warning_level FROM previous)
                """, ids);
            save.Parameters.AddWithValue("average", row.AverageScore);
            save.Parameters.AddWithValue("credits", row.EarnedCredits);
            save.Parameters.AddWithValue("warning", row.WarningLevel);
            foreach (var (added, warned) in await Sql.ReadAllAsync(save, r => (r.GetBoolean(0), r.GetBoolean(1)), ct))
            {
                Count(summaries, ids.Semester, added);
                if (warned) warnings.Add((ids.Semester, ids.Student));
            }
        }
        await RecordAsync(delivery, "course_results.received", results, ct);
        await RecordAsync(delivery, "student_semesters.received", summaries, ct);
        await ReceiveScholarshipsAsync(delivery, problems, ct);
        await NotifyAsync(delivery, warnings, ct);
    }

    private async Task ReceiveScholarshipsAsync(SchoolDelivery delivery, List<string> problems, CancellationToken ct)
    {
        var received = new Dictionary<Guid, List<Guid>>();
        var counts = new Dictionary<Guid, (int Added, int Changed)>();
        foreach (var row in delivery.Data.Scholarships)
        {
            if (await FindAsync(delivery, row.Origin, row.SemesterCode, row.StudentCode, null, problems, ct) is not { } ids) continue;
            if (!received.TryGetValue(ids.Semester, out var students)) received[ids.Semester] = students = [];
            students.Add(ids.Student);
            Count(counts, ids.Semester, await SaveScholarshipAsync(delivery, row, ids, students.Count, ct));
        }
        if (problems.Count > 0) return;
        foreach (var (semester, students) in received)
        {
            var removed = await RemoveScholarshipsAsync(delivery, semester, students, ct);
            var (added, changed) = counts.GetValueOrDefault(semester);
            if (added + changed + removed > 0)
                await audit.RecordAsync(delivery.Connection, delivery.Transaction,
                    new(Actor.System, "scholarships.received", "semesters", semester, null, new { added, changed, removed }), ct);
        }
    }

    private static async Task<object?> SaveScholarshipAsync(SchoolDelivery delivery, SchoolScholarship row, Keys ids, int position,
        CancellationToken ct)
    {
        await using var save = Command(delivery, """
            INSERT INTO scholarship_awards AS w (semester_id, student_id, position, cohort, program, number,
                class_code, average_score, conduct_score, rank, note)
            VALUES (@semester, @student, @position, @cohort, @program, @number, @class, @average, @conduct, @rank, @note)
            ON CONFLICT (semester_id, student_id) DO UPDATE
            SET position=EXCLUDED.position, cohort=EXCLUDED.cohort, program=EXCLUDED.program, number=EXCLUDED.number,
                class_code=EXCLUDED.class_code, average_score=EXCLUDED.average_score, conduct_score=EXCLUDED.conduct_score,
                rank=EXCLUDED.rank, note=EXCLUDED.note, updated_at=now()
            WHERE (w.position, w.cohort, w.program, w.number, w.class_code, w.average_score, w.conduct_score, w.rank, w.note)
                IS DISTINCT FROM (EXCLUDED.position, EXCLUDED.cohort, EXCLUDED.program, EXCLUDED.number, EXCLUDED.class_code,
                    EXCLUDED.average_score, EXCLUDED.conduct_score, EXCLUDED.rank, EXCLUDED.note)
            RETURNING created_at=updated_at
            """, ids);
        save.Parameters.AddWithValue("position", position);
        save.Parameters.AddWithValue("cohort", row.Cohort);
        save.Parameters.AddWithValue("program", row.Program);
        save.Parameters.AddWithValue("number", row.Number);
        save.Parameters.AddWithValue("class", row.ClassCode);
        save.Parameters.AddWithValue("average", row.AverageScore);
        save.Parameters.AddWithValue("conduct", row.ConductScore);
        save.Parameters.AddWithValue("rank", row.Rank);
        Sql.AddText(save, "note", row.Note);
        return await save.ExecuteScalarAsync(ct);
    }

    /// <summary>The file holds the full list of a semester, so whoever is not in it any more goes away.</summary>
    private static async Task<int> RemoveScholarshipsAsync(SchoolDelivery delivery, Guid semester, List<Guid> students, CancellationToken ct)
    {
        await using var remove = delivery.CreateCommand(
            "DELETE FROM scholarship_awards WHERE semester_id=@semester AND NOT (student_id=ANY(@students))");
        remove.Parameters.AddWithValue("semester", semester);
        remove.Parameters.AddWithValue("students", students.ToArray());
        return await remove.ExecuteNonQueryAsync(ct);
    }

    private sealed record Keys(Guid Semester, Guid Student, Guid? Course);

    private static async Task<Keys?> FindAsync(SchoolDelivery delivery, string origin, string semester, string student,
        string? course, List<string> problems, CancellationToken ct)
    {
        await using var find = delivery.CreateCommand("""
            SELECT (SELECT id FROM semesters WHERE code=@semester),
                (SELECT id FROM students WHERE student_code=@student),
                (SELECT id FROM courses WHERE code=@course)
            """);
        find.Parameters.AddWithValue("semester", semester);
        find.Parameters.AddWithValue("student", student);
        Sql.AddText(find, "course", course);
        var (semesterId, studentId, courseId) = (await Sql.ReadAllAsync(find,
            r => (Sql.ReadValue<Guid>(r, 0), Sql.ReadValue<Guid>(r, 1), Sql.ReadValue<Guid>(r, 2)), ct)).Single();
        if (semesterId is null) problems.Add($"{origin}: không có học kỳ mang mã {semester}.");
        if (studentId is null) problems.Add($"{origin}: không có sinh viên mang mã {student}.");
        if (course is not null && courseId is null) problems.Add($"{origin}: không có học phần mang mã {course}.");
        return semesterId is { } term && studentId is { } person && (course is null || courseId is not null)
            ? new(term, person, courseId) : null;
    }

    private static NpgsqlCommand Command(SchoolDelivery delivery, string sql, Keys ids)
    {
        var command = delivery.CreateCommand(sql);
        command.Parameters.AddWithValue("semester", ids.Semester);
        command.Parameters.AddWithValue("student", ids.Student);
        return command;
    }

    private static void Count(Dictionary<Guid, (int Added, int Changed)> counts, Guid semester, object? inserted)
    {
        if (inserted is not bool added) return;
        var count = counts.GetValueOrDefault(semester);
        counts[semester] = added ? (count.Added + 1, count.Changed) : (count.Added, count.Changed + 1);
    }

    private async Task RecordAsync(SchoolDelivery delivery, string action, Dictionary<Guid, (int Added, int Changed)> counts,
        CancellationToken ct)
    {
        foreach (var (semester, (added, changed)) in counts)
            await audit.RecordAsync(delivery.Connection, delivery.Transaction,
                new(Actor.System, action, "semesters", semester, null, new { added, changed }), ct);
    }

    private async Task NotifyAsync(SchoolDelivery delivery, HashSet<(Guid Semester, Guid Student)> warnings, CancellationToken ct)
    {
        if (warnings.Count == 0) return;
        await using var command = delivery.CreateCommand($"""
            SELECT DISTINCT s.class_id, a.lecturer_id
            FROM unnest(@semesters, @students) AS changed(semester_id, student_id)
            JOIN students s ON s.id=changed.student_id
            JOIN class_advisers a ON a.class_id=s.class_id
                AND {AdvisingScope.ActivePeriod}
            WHERE {AdvisingScope.Studying} AND changed.semester_id=(
                SELECT t.id FROM semesters t
                WHERE EXISTS (SELECT 1 FROM student_semesters ss JOIN students peer ON peer.id=ss.student_id
                    WHERE ss.semester_id=t.id AND peer.faculty_id=s.faculty_id)
                ORDER BY t.starts_on DESC, t.code DESC LIMIT 1)
            """);
        command.Parameters.AddWithValue("semesters", warnings.Select(x => x.Semester).ToArray());
        command.Parameters.AddWithValue("students", warnings.Select(x => x.Student).ToArray());
        foreach (var (classId, adviser) in await Sql.ReadAllAsync(command, r => (r.GetGuid(0), r.GetGuid(1)), ct))
            await notifications.SendAsync(delivery.Connection, delivery.Transaction,
                new([adviser], WarningMessageRights.Kind, "student_classes", classId), ct);
    }
}
