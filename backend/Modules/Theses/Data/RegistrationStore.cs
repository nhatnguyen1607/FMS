using Fms.Lecturers.Interfaces;
using Fms.Shared.Http;
using Fms.Shared.Infrastructure;
using Fms.Shared.Interfaces;
using Fms.Theses.Models;
using Npgsql;

namespace Fms.Theses.Data;

internal sealed record TopicContent(string TitleVi, string TitleEn, Guid SupervisorId);

internal sealed record RegistrationContent(Guid StudentId, Guid SemesterId, Guid DepartmentId, TopicContent Topic, DateOnly[]? Deadlines);

/// <summary>Registers theses and changes who and what they are about. Callers check the role first.</summary>
internal sealed class RegistrationStore(ThesisChanges changes, IFacultyLimits limits)
{
    private static readonly Refusal UnknownLecturer = new(400, "Hãy chọn một giảng viên đang hoạt động trong Khoa.");

    internal async Task<(Guid? Id, Refusal? Refusal)> RegisterAsync(RegistrationContent content, ThesisScope scope, Actor actor, CancellationToken ct)
    {
        await using var change = await changes.StartAsync(actor, ct);
        if (await FindPlaceAsync(change, content, scope) is not { } place)
            return (null, new(400, "Hãy chọn học kỳ và Bộ môn trong phạm vi của bạn."));
        if (await changes.IsYearClosedAsync(change, place.AcademicYear, place.FacultyId, content.Topic.SupervisorId)) return (null, ThesisChanges.ClosedYear);
        if (await LockStudentAsync(change, content.StudentId, place.FacultyId) is { } student) return (null, student);
        if (await CheckAttemptsAsync(change, content.StudentId, place.StartsOn) is { } attempts) return (null, attempts);

        var supervision = new Supervision(content.Topic.SupervisorId, place.FacultyId, content.SemesterId, place.AcademicYear);
        if (await CheckSupervisorAsync(change, supervision) is { } supervisor) return (null, supervisor);

        await change.LockTextAsync($"theses/deadlines/{place.FacultyId}/{content.SemesterId}");
        var dates = (await FindDeadlinesAsync(change, place.FacultyId, content.SemesterId))?.Dates ?? content.Deadlines;
        if (dates is null) return (null, new(400, "Hãy đặt hạn của bốn mốc cho học kỳ này."));

        var id = await AddAsync(change, content);
        await AddMilestonesAsync(change, id, dates);
        await change.RecordAsync("thesis.registered", "theses", id, null, new
        {
            content.StudentId, content.SemesterId, content.DepartmentId, content.Topic.TitleVi, content.Topic.TitleEn,
            content.Topic.SupervisorId, deadlines = dates,
        });
        await change.NotifyAsync("thesis.registered", "theses", id, [content.Topic.SupervisorId]);
        await change.CommitAsync();
        return (id, null);
    }

    internal Task<Refusal?> EditAsync(Guid thesisId, TopicContent topic, VersionCheck version, ThesisScope scope, Actor actor, CancellationToken ct) =>
        changes.RunAsync(thesisId, scope, actor, ThesisRules.CheckEdit, async (change, thesis) =>
        {
            if (topic.SupervisorId != thesis.Facts.SupervisorId)
            {
                if (topic.SupervisorId == thesis.Facts.ReviewerId)
                    return new(400, "Giảng viên này đang phản biện khóa luận nên không thể hướng dẫn.");
                if (topic.SupervisorId == thesis.Facts.CouncilSecretaryId) return new(409, ThesisRules.SupervisorIsSecretary);
                var supervision = new Supervision(topic.SupervisorId, thesis.FacultyId, thesis.SemesterId, thesis.AcademicYear);
                if (await CheckSupervisorAsync(change, supervision) is { } refusal) return refusal;
            }

            await using var command = change.CreateCommand(
                "UPDATE theses SET title_vi=@title_vi, title_en=@title_en, supervisor_id=@supervisor WHERE id=@id");
            command.Parameters.AddWithValue("id", thesisId);
            AddTopic(command, topic);
            await command.ExecuteNonQueryAsync(ct);
            await change.RecordAsync("thesis.changed", "theses", thesisId,
                new TopicContent(thesis.TitleVi, thesis.TitleEn, thesis.Facts.SupervisorId), topic);
            if (topic.SupervisorId != thesis.Facts.SupervisorId)
                await change.NotifyAsync("thesis.supervisor_changed", "theses", thesisId, [topic.SupervisorId, thesis.Facts.SupervisorId]);
            return null;
        }, ct, version);

    /// <summary>The student may register again at once, also in the same semester. The history keeps what was registered.</summary>
    internal Task<Refusal?> CancelAsync(Guid thesisId, string reason, VersionCheck version, ThesisScope scope, Actor actor, CancellationToken ct) =>
        changes.RunAsync(thesisId, scope, actor, ThesisRules.CheckCancel, async (change, thesis) =>
        {
            await using var command = change.CreateCommand("""
                DELETE FROM thesis_milestones WHERE thesis_id=@id;
                DELETE FROM theses WHERE id=@id RETURNING student_id
                """);
            command.Parameters.AddWithValue("id", thesisId);
            var studentId = (Guid)(await command.ExecuteScalarAsync(ct))!;
            await change.RecordAsync("thesis.cancelled", "theses", thesisId, new
            {
                studentId, thesis.SemesterId, thesis.Facts.DepartmentId, thesis.TitleVi, thesis.TitleEn, thesis.Facts.SupervisorId,
                thesis.Facts.ReviewerId,
            }, new { reason });
            Guid[] people = thesis.Facts.ReviewerId is { } reviewer ? [thesis.Facts.SupervisorId, reviewer] : [thesis.Facts.SupervisorId];
            await change.NotifyAsync("thesis.cancelled", "theses", thesisId, people);
            return null;
        }, ct, version);

    internal Task<Refusal?> ChooseReviewerAsync(Guid thesisId, Guid reviewerId, VersionCheck version, ThesisScope scope, Actor actor,
        CancellationToken ct) =>
        changes.RunAsync(thesisId, scope, actor, ThesisRules.CheckReviewer, async (change, thesis) =>
        {
            if (reviewerId == thesis.Facts.SupervisorId) return new(400, "Giảng viên phản biện phải khác giảng viên hướng dẫn.");
            if (!await CanTeachAsync(change, thesis.FacultyId, [reviewerId])) return UnknownLecturer;
            await using var command = change.CreateCommand("UPDATE theses SET reviewer_id=@reviewer WHERE id=@id");
            command.Parameters.AddWithValue("id", thesisId);
            command.Parameters.AddWithValue("reviewer", reviewerId);
            await command.ExecuteNonQueryAsync(ct);
            await change.RecordAsync("thesis.reviewer_chosen", "theses", thesisId, new { thesis.Facts.ReviewerId }, new { reviewerId });
            await change.NotifyAsync("thesis.reviewer_chosen", "theses", thesisId, [reviewerId]);
            if (thesis.Facts.ReviewerId is { } former)
                await change.NotifyAsync("thesis.reviewer_changed", "theses", thesisId,
                    new[] { former, thesis.Facts.CouncilSecretaryId ?? former }.Except([reviewerId]).ToList());
            return null;
        }, ct, version, facts => facts.ReviewerId == reviewerId);

    /// <summary>Gives every open thesis of the faculty in the semester the same dates. Milestones that are completed keep theirs.</summary>
    internal async Task<(int Changed, Refusal? Refusal)> SetDeadlinesAsync(Guid semesterId, DateOnly[] dates, VersionCheck version,
        ThesisScope scope, Actor actor, CancellationToken ct)
    {
        await using var change = await changes.StartAsync(actor, ct);
        var faculty = scope.FacultyId!.Value;
        await using var semester = change.CreateCommand("SELECT academic_year FROM semesters WHERE id=@semester");
        semester.Parameters.AddWithValue("semester", semesterId);
        var noTheses = new Refusal(409, "Học kỳ này chưa có khóa luận nào đang làm trong Khoa.");
        if (await semester.ExecuteScalarAsync(ct) is not short year) return (0, noTheses);
        if (await changes.IsYearClosedAsync(change, year, faculty)) return (0, ThesisChanges.ClosedYear);

        await change.LockTextAsync($"theses/deadlines/{faculty}/{semesterId}");
        await using var find = change.CreateCommand($"""
            SELECT t.id,t.supervisor_id FROM theses t JOIN departments d ON d.id=t.department_id
            WHERE t.semester_id=@semester AND d.faculty_id=@faculty AND t.status='{ThesisStatus.InProgress}' ORDER BY t.id FOR UPDATE OF t
            """);
        find.Parameters.AddWithValue("semester", semesterId);
        find.Parameters.AddWithValue("faculty", faculty);
        var theses = await Sql.ReadAllAsync(find, reader => (Id: reader.GetGuid(0), Supervisor: reader.GetGuid(1)), ct);
        if (theses.Count == 0) return (0, noTheses);

        if (await changes.IsYearClosedAsync(change, year, faculty, theses.Select(t => t.Supervisor).Distinct().ToArray()))
            return (0, ThesisChanges.ClosedYear);
        var current = await FindDeadlinesAsync(change, faculty, semesterId);
        if (current?.Version is { } latest && version.Check(latest) is { } outdated) return (0, outdated);

        foreach (var thesis in theses) await SaveDeadlinesAsync(change, thesis.Id, dates);
        await change.CommitAsync();
        return (theses.Count, null);
    }

    private static async Task SaveDeadlinesAsync(Change change, Guid thesisId, DateOnly[] dates)
    {
        var old = await ReadDatesAsync(change, thesisId);
        await using var command = change.CreateCommand("""
            UPDATE thesis_milestones SET due_on=(@dates::date[])[step], updated_at = clock_timestamp()
            WHERE thesis_id=@id AND completed_at IS NULL AND due_on<>(@dates::date[])[step]
            """);
        command.Parameters.AddWithValue("id", thesisId);
        command.Parameters.AddWithValue("dates", dates);
        if (await command.ExecuteNonQueryAsync(change.Ct) == 0) return;
        await change.RecordAsync("thesis.deadlines_set", "theses", thesisId, new { deadlines = old },
            new { deadlines = await ReadDatesAsync(change, thesisId) });
    }

    private static async Task<List<DateOnly>> ReadDatesAsync(Change change, Guid thesisId)
    {
        await using var command = change.CreateCommand("SELECT due_on FROM thesis_milestones WHERE thesis_id=@id ORDER BY step");
        command.Parameters.AddWithValue("id", thesisId);
        return await Sql.ReadAllAsync(command, reader => reader.GetFieldValue<DateOnly>(0), change.Ct);
    }

    private static async Task<Deadlines?> FindDeadlinesAsync(Change change, Guid facultyId, Guid semesterId)
    {
        await using var command = change.CreateCommand(
            $"SELECT semester_id,dates,version FROM ({ThesisReader.SemesterDeadlines}) known WHERE semester_id=@semester");
        command.Parameters.AddWithValue("faculty", facultyId);
        command.Parameters.AddWithValue("semester", semesterId);
        return (await Sql.ReadAllAsync(command, ThesisReader.ReadDeadlines, change.Ct)).SingleOrDefault();
    }

    private sealed record RegistrationPlace(Guid FacultyId, DateOnly StartsOn, short AcademicYear);

    private static async Task<RegistrationPlace?> FindPlaceAsync(Change change, RegistrationContent content, ThesisScope scope)
    {
        await using var command = change.CreateCommand("""
            SELECT d.faculty_id,s.starts_on,s.academic_year FROM departments d CROSS JOIN semesters s
            WHERE d.id=@department AND s.id=@semester AND d.faculty_id=@faculty AND (@own IS NULL OR d.id=@own)
            """);
        command.Parameters.AddWithValue("department", content.DepartmentId);
        command.Parameters.AddWithValue("semester", content.SemesterId);
        Sql.AddId(command, "faculty", scope.FacultyId);
        Sql.AddId(command, "own", scope.DepartmentId);
        return (await Sql.ReadAllAsync(command, reader => new RegistrationPlace(reader.GetGuid(0), reader.GetFieldValue<DateOnly>(1),
            reader.GetInt16(2)), change.Ct)).SingleOrDefault();
    }

    /// <summary>Two registrations of the same student wait for each other.</summary>
    private static async Task<Refusal?> LockStudentAsync(Change change, Guid studentId, Guid facultyId)
    {
        await using var command = change.CreateCommand(
            $"SELECT {StudentSql.Studying} FROM students WHERE id=@student AND faculty_id=@faculty FOR NO KEY UPDATE");
        command.Parameters.AddWithValue("student", studentId);
        command.Parameters.AddWithValue("faculty", facultyId);
        return await command.ExecuteScalarAsync(change.Ct) switch
        {
            true => null,
            false => new(409, "Sinh viên đã bị buộc thôi học hoặc đã tốt nghiệp nên không đăng ký khóa luận được."),
            _ => new(400, "Hãy chọn một sinh viên của Khoa."),
        };
    }

    private static async Task<Refusal?> CheckAttemptsAsync(Change change, Guid studentId, DateOnly startsOn)
    {
        await using var command = change.CreateCommand("""
            SELECT t.status,s.starts_on FROM theses t JOIN semesters s ON s.id=t.semester_id WHERE t.student_id=@student
            """);
        command.Parameters.AddWithValue("student", studentId);
        var attempts = await Sql.ReadAllAsync(command, reader => (Status: reader.GetString(0), StartsOn: reader.GetFieldValue<DateOnly>(1)), change.Ct);
        if (attempts.Any(attempt => attempt.Status == ThesisStatus.InProgress)) return new(409, "Sinh viên đang có một khóa luận chưa kết thúc.");
        if (attempts.Any(attempt => attempt.Status == ThesisStatus.Passed)) return new(409, "Sinh viên đã đạt khóa luận.");
        return attempts.Any(attempt => attempt.StartsOn >= startsOn)
            ? new(409, "Sinh viên không đạt khóa luận chỉ được đăng ký lại ở học kỳ sau.")
            : null;
    }

    private sealed record Supervision(Guid LecturerId, Guid FacultyId, Guid SemesterId, short AcademicYear);

    /// <summary>The faculty decides the limit (BR-ASG-04). Without an approved one there is none.</summary>
    private async Task<Refusal?> CheckSupervisorAsync(Change change, Supervision supervision)
    {
        if (!await CanTeachAsync(change, supervision.FacultyId, [supervision.LecturerId])) return UnknownLecturer;
        var limit = await limits.FindAsync(change.Connection, supervision.FacultyId, supervision.AcademicYear, RuleCodes.SupervisedTheses, change.Ct);
        if (limit is null) return null;

        await change.LockTextAsync($"theses/supervisor/{supervision.LecturerId}/{supervision.SemesterId}");
        await using var command = change.CreateCommand(
            $"SELECT count(*) FROM theses WHERE supervisor_id=@lecturer AND semester_id=@semester AND status<>'{ThesisStatus.Failed}'");
        command.Parameters.AddWithValue("lecturer", supervision.LecturerId);
        command.Parameters.AddWithValue("semester", supervision.SemesterId);
        var supervising = (long)(await command.ExecuteScalarAsync(change.Ct))!;
        return supervising >= limit
            ? new(409, $"Giảng viên đang hướng dẫn {supervising} khóa luận trong học kỳ này, đã đủ mức tối đa {limit:0.##}.")
            : null;
    }

    /// <summary>True when every person may supervise, review or sit in a council of the faculty.</summary>
    internal static async Task<bool> CanTeachAsync(Change change, Guid facultyId, Guid[] lecturerIds)
    {
        await using var command = change.CreateCommand($"SELECT count(*)::int FROM users u WHERE u.id=ANY(@lecturers) AND {ThesesSql.CanTeach}");
        command.Parameters.AddWithValue("faculty", facultyId);
        command.Parameters.AddWithValue("lecturers", lecturerIds);
        return (int)(await command.ExecuteScalarAsync(change.Ct))! == lecturerIds.Length;
    }

    private static async Task<Guid> AddAsync(Change change, RegistrationContent content)
    {
        await using var command = change.CreateCommand("""
            INSERT INTO theses (student_id, semester_id, department_id, supervisor_id, title_vi, title_en)
            VALUES (@student, @semester, @department, @supervisor, @title_vi, @title_en) RETURNING id
            """);
        command.Parameters.AddWithValue("student", content.StudentId);
        command.Parameters.AddWithValue("semester", content.SemesterId);
        command.Parameters.AddWithValue("department", content.DepartmentId);
        AddTopic(command, content.Topic);
        return (Guid)(await command.ExecuteScalarAsync(change.Ct))!;
    }

    private static void AddTopic(NpgsqlCommand command, TopicContent topic)
    {
        command.Parameters.AddWithValue("supervisor", topic.SupervisorId);
        command.Parameters.AddWithValue("title_vi", topic.TitleVi);
        command.Parameters.AddWithValue("title_en", topic.TitleEn);
    }

    private static async Task AddMilestonesAsync(Change change, Guid thesisId, DateOnly[] dates)
    {
        await using var command = change.CreateCommand("""
            INSERT INTO thesis_milestones (thesis_id, step, due_on)
            SELECT @id, step, due_on FROM unnest(@dates::date[]) WITH ORDINALITY AS milestone (due_on, step)
            """);
        command.Parameters.AddWithValue("id", thesisId);
        command.Parameters.AddWithValue("dates", dates);
        await command.ExecuteNonQueryAsync(change.Ct);
    }
}
