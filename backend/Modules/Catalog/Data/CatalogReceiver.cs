using Fms.Shared.Interfaces;
using NpgsqlTypes;

namespace Fms.Catalog.Data;

/// <summary>Saves the semesters, courses and students that the school sent. Rows that are no longer sent stay, because plans and theses point at them.</summary>
internal sealed class CatalogReceiver(IAuditLog audit, CurriculumReceiver curriculum)
{
    internal async Task ReceiveAsync(SchoolDelivery delivery, CancellationToken ct)
    {
        foreach (var semester in delivery.Data.Semesters) await SaveSemesterAsync(delivery, semester, ct);
        await curriculum.ReceiveMajorsAsync(delivery, ct);
        var problems = new List<string>();
        foreach (var course in delivery.Data.Courses) await SaveCourseAsync(delivery, course, problems, ct);
        foreach (var student in delivery.Data.Students) await SaveStudentAsync(delivery, student, problems, ct);
        SchoolDataException.ThrowIfAny(problems);
        await curriculum.ReceiveProgramsAsync(delivery, ct);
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
        await using var findDepartment = delivery.CreateCommand("SELECT id FROM departments WHERE code=@code");
        findDepartment.Parameters.AddWithValue("code", course.DepartmentCode);
        if (await findDepartment.ExecuteScalarAsync(ct) is not Guid departmentId)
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
        await using var findFaculty = delivery.CreateCommand("SELECT id FROM faculties WHERE code=@code");
        findFaculty.Parameters.AddWithValue("code", student.FacultyCode);
        if (await findFaculty.ExecuteScalarAsync(ct) is not Guid facultyId)
        {
            problems.Add($"{student.Origin}: không có Khoa mang mã {student.FacultyCode}.");
            return;
        }
        if (await BelongsToAnotherAsync(delivery, student, ct))
        {
            problems.Add($"{student.Origin}: email đang thuộc một sinh viên có mã khác trong FMS.");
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
