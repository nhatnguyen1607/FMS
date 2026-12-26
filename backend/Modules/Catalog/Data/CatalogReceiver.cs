using Fms.Shared.Infrastructure;
using Fms.Shared.Interfaces;
using NpgsqlTypes;

namespace Fms.Catalog.Data;

/// <summary>Saves the semesters, courses and students that the school sent. Rows that are no longer sent stay, because plans and theses point at them.</summary>
internal sealed class CatalogReceiver(IAuditLog audit, CurriculumReceiver curriculum, StudentClassReceiver classes)
{
    internal async Task ReceiveAsync(SchoolDelivery delivery, CancellationToken ct)
    {
        foreach (var semester in delivery.Data.Semesters) await SaveSemesterAsync(delivery, semester, ct);
        await curriculum.ReceiveMajorsAsync(delivery, ct);
        var problems = new List<string>();
        foreach (var course in delivery.Data.Courses) await SaveCourseAsync(delivery, course, problems, ct);
        foreach (var student in delivery.Data.Students) await SaveStudentAsync(delivery, student, problems, ct);
        foreach (var status in delivery.Data.StudentStatuses) await SaveStatusAsync(delivery, status, problems, ct);
        await classes.ReceiveAsync(delivery, problems, ct);
        SchoolDataException.ThrowIfAny(problems);
        await curriculum.ReceiveProgramsAsync(delivery, ct);
    }

    private sealed record StatusValues(string StudyStatus, DateOnly? StatusDecidedOn, Guid? StatusSemesterId);

    private async Task SaveStatusAsync(SchoolDelivery delivery, SchoolStudentStatus row, List<string> problems, CancellationToken ct)
    {
        var semester = await delivery.FindIdAsync("semesters", row.SemesterCode, ct);
        await using var find = delivery.CreateCommand("""
            SELECT id, study_status, status_decided_on, status_semester_id FROM students WHERE student_code=@code FOR UPDATE
            """);
        find.Parameters.AddWithValue("code", row.StudentCode);
        var student = (await Sql.ReadAllAsync(find, r => new
        {
            Id = r.GetGuid(0), Status = new StatusValues(r.GetString(1), Sql.ReadValue<DateOnly>(r, 2), Sql.ReadValue<Guid>(r, 3))
        }, ct)).SingleOrDefault();
        if (semester is null) problems.Add($"{row.Origin}: không có học kỳ mang mã {row.SemesterCode}.");
        if (student is null) problems.Add($"{row.Origin}: không có sinh viên mang mã {row.StudentCode}.");
        if (semester is null || student is null) return;
        var next = new StatusValues(row.Status, row.DecidedOn, semester);
        if (student.Status == next) return;
        await using var save = delivery.CreateCommand("""
            UPDATE students SET study_status=@status, status_decided_on=@day, status_semester_id=@semester, updated_at=now()
            WHERE id=@id
            """);
        save.Parameters.AddWithValue("status", row.Status);
        save.Parameters.AddWithValue("day", row.DecidedOn);
        save.Parameters.AddWithValue("semester", semester.Value);
        save.Parameters.AddWithValue("id", student.Id);
        await save.ExecuteNonQueryAsync(ct);
        await audit.RecordAsync(delivery.Connection, delivery.Transaction, new(Actor.System, "student.status_received",
            "students", student.Id, student.Status, next), ct);
    }

    private async Task SaveSemesterAsync(SchoolDelivery delivery, SchoolSemester semester, CancellationToken ct)
    {
        await using var command = delivery.CreateCommand("""
            INSERT INTO semesters (code, academic_year, starts_on, ends_on)
            VALUES (@code, left(@code, 4)::smallint, @starts, @ends)
            ON CONFLICT (code) DO UPDATE SET starts_on=EXCLUDED.starts_on, ends_on=EXCLUDED.ends_on, updated_at = now()
            WHERE (semesters.starts_on,semesters.ends_on) IS DISTINCT FROM (EXCLUDED.starts_on,EXCLUDED.ends_on)
            RETURNING id
            """);
        command.Parameters.AddWithValue("code", semester.Code);
        command.Parameters.AddWithValue("starts", semester.StartsOn);
        command.Parameters.AddWithValue("ends", semester.EndsOn);
        if (await command.ExecuteScalarAsync(ct) is Guid id)
            await audit.RecordAsync(delivery.Connection, delivery.Transaction, new(Actor.System, "semester.received", "semesters", id, null,
                new { semester.Code, semester.StartsOn, semester.EndsOn }), ct);
    }

    private async Task SaveCourseAsync(SchoolDelivery delivery, SchoolCourse course, List<string> problems, CancellationToken ct)
    {
        if (await delivery.FindIdAsync("departments", course.DepartmentCode, ct) is not { } departmentId)
        {
            problems.Add($"{course.Origin}: không có Bộ môn mang mã {course.DepartmentCode}.");
            return;
        }

        await using var command = delivery.CreateCommand("""
            INSERT INTO courses (department_id, code, name, credits) VALUES (@department, @code, @name, @credits)
            ON CONFLICT (code) DO UPDATE
            SET department_id=EXCLUDED.department_id, name=EXCLUDED.name, credits=EXCLUDED.credits, updated_at = now()
            WHERE (courses.department_id,courses.name,courses.credits)
                IS DISTINCT FROM (EXCLUDED.department_id,EXCLUDED.name,EXCLUDED.credits)
            RETURNING id
            """);
        command.Parameters.AddWithValue("department", departmentId);
        command.Parameters.AddWithValue("code", course.Code);
        command.Parameters.AddWithValue("name", course.Name);
        command.Parameters.AddWithValue("credits", course.Credits);
        if (await command.ExecuteScalarAsync(ct) is Guid id)
            await audit.RecordAsync(delivery.Connection, delivery.Transaction, new(Actor.System, "course.received", "courses", id, null,
                new { departmentId, course.Code, course.Name, course.Credits }), ct);
    }

    private async Task SaveStudentAsync(SchoolDelivery delivery, SchoolStudent student, List<string> problems, CancellationToken ct)
    {
        if (await delivery.FindIdAsync("faculties", student.FacultyCode, ct) is not { } facultyId)
        {
            problems.Add($"{student.Origin}: không có Khoa mang mã {student.FacultyCode}.");
            return;
        }
        if (await BelongsToAnotherAsync(delivery, student, ct))
        {
            problems.Add($"{student.Origin}: email đang thuộc một sinh viên có mã khác trong FMS.");
            return;
        }

        await using var currentClass = delivery.CreateCommand("""
            SELECT c.code FROM students s JOIN student_classes c ON c.id=s.class_id
            WHERE s.student_code=@code AND c.faculty_id<>@faculty
            """);
        currentClass.Parameters.AddWithValue("code", student.Code);
        currentClass.Parameters.AddWithValue("faculty", facultyId);
        if (await currentClass.ExecuteScalarAsync(ct) is string classCode)
        {
            problems.Add($"{student.Origin}: sinh viên {student.Code} không thuộc Khoa của lớp {classCode}.");
            return;
        }

        await using var command = delivery.CreateCommand("""
            INSERT INTO students (faculty_id, student_code, full_name, email) VALUES (@faculty, @code, @name, @email)
            ON CONFLICT (student_code) DO UPDATE
            SET faculty_id=EXCLUDED.faculty_id, full_name=EXCLUDED.full_name, email=EXCLUDED.email, updated_at = now()
            WHERE (students.faculty_id,students.full_name,students.email)
                IS DISTINCT FROM (EXCLUDED.faculty_id,EXCLUDED.full_name,EXCLUDED.email)
            RETURNING id
            """);
        command.Parameters.AddWithValue("faculty", facultyId);
        command.Parameters.AddWithValue("code", student.Code);
        command.Parameters.AddWithValue("name", student.Name);
        command.Parameters.AddWithValue("email", NpgsqlDbType.Text, (object?)student.Email ?? DBNull.Value);
        if (await command.ExecuteScalarAsync(ct) is Guid id)
            await audit.RecordAsync(delivery.Connection, delivery.Transaction, new(Actor.System, "student.received", "students", id, null,
                new { facultyId, student.Code, student.Name, student.Email }), ct);
    }

    private static async Task<bool> BelongsToAnotherAsync(SchoolDelivery delivery, SchoolStudent student, CancellationToken ct)
    {
        if (student.Email is null) return false;
        await using var command = delivery.CreateCommand("SELECT EXISTS (SELECT 1 FROM students WHERE email=@email AND student_code<>@code)");
        command.Parameters.AddWithValue("email", student.Email);
        command.Parameters.AddWithValue("code", student.Code);
        return (bool)(await command.ExecuteScalarAsync(ct))!;
    }
}
