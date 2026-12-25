using Fms.Shared.Interfaces;

namespace Fms.Catalog.Data;

/// <summary>Saves the semesters and courses that the school sent. Rows that are no longer sent stay, because plans point at them.</summary>
internal sealed class CatalogReceiver(IAuditLog audit)
{
    internal async Task ReceiveAsync(SchoolDelivery delivery, CancellationToken ct)
    {
        foreach (var semester in delivery.Data.Semesters) await SaveSemesterAsync(delivery, semester, ct);
        var problems = new List<string>();
        foreach (var course in delivery.Data.Courses) await SaveCourseAsync(delivery, course, problems, ct);
        SchoolDataException.ThrowIfAny(problems);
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
}
