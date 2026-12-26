using Fms.Shared.Interfaces;
using Fms.Shared.Infrastructure;

namespace Fms.Catalog.Data;

internal sealed class StudentClassReceiver(IAuditLog audit)
{
    internal async Task ReceiveAsync(SchoolDelivery delivery, List<string> problems, CancellationToken ct)
    {
        foreach (var row in delivery.Data.StudentClasses) await SaveClassAsync(delivery, row, problems, ct);
        foreach (var row in delivery.Data.ClassStudents) await SaveMemberAsync(delivery, row, problems, ct);
    }

    private async Task SaveClassAsync(SchoolDelivery delivery, SchoolStudentClass row, List<string> problems, CancellationToken ct)
    {
        if (await delivery.FindIdAsync("faculties", row.FacultyCode, ct) is not { } facultyId)
        {
            problems.Add($"{row.Origin}: không có Khoa mang mã {row.FacultyCode}.");
            return;
        }

        await using var blocked = delivery.CreateCommand("""
            SELECT EXISTS (SELECT 1 FROM student_classes c JOIN students s ON s.class_id=c.id
                WHERE c.code=@code AND c.faculty_id<>@faculty)
            """);
        blocked.Parameters.AddWithValue("code", row.Code);
        blocked.Parameters.AddWithValue("faculty", facultyId);
        if (await blocked.ExecuteScalarAsync(ct) is true)
        {
            problems.Add($"{row.Origin}: lớp {row.Code} đã có sinh viên nên không thể chuyển sang Khoa khác.");
            return;
        }

        await using var save = delivery.CreateCommand("""
            INSERT INTO student_classes (code, faculty_id, cohort) VALUES (@code, @faculty, @cohort)
            ON CONFLICT (code) DO UPDATE SET faculty_id=EXCLUDED.faculty_id, cohort=EXCLUDED.cohort, updated_at=now()
            WHERE (student_classes.faculty_id, student_classes.cohort) IS DISTINCT FROM (EXCLUDED.faculty_id, EXCLUDED.cohort)
            RETURNING id
            """);
        save.Parameters.AddWithValue("code", row.Code);
        save.Parameters.AddWithValue("faculty", facultyId);
        save.Parameters.AddWithValue("cohort", row.Cohort);
        if (await save.ExecuteScalarAsync(ct) is Guid id)
            await audit.RecordAsync(delivery.Connection, delivery.Transaction, new(Actor.System, "student_class.received",
                "student_classes", id, null, new { row.Code, facultyId, row.Cohort }), ct);
    }

    private async Task SaveMemberAsync(SchoolDelivery delivery, SchoolClassStudent row, List<string> problems, CancellationToken ct)
    {
        await using var find = delivery.CreateCommand("""
            SELECT c.id, s.id, s.class_id, c.faculty_id=s.faculty_id
            FROM (SELECT 1) seed
            LEFT JOIN student_classes c ON c.code=@class
            LEFT JOIN students s ON s.student_code=@student
            """);
        find.Parameters.AddWithValue("class", row.ClassCode);
        find.Parameters.AddWithValue("student", row.StudentCode);
        var (classId, studentId, oldClassId, sameFaculty) = (await Sql.ReadAllAsync(find,
            r => (Sql.ReadValue<Guid>(r, 0), Sql.ReadValue<Guid>(r, 1), Sql.ReadValue<Guid>(r, 2),
                Sql.ReadValue<bool>(r, 3)), ct)).Single();
        if (classId is null) problems.Add($"{row.Origin}: không có lớp mang mã {row.ClassCode}.");
        if (studentId is null) problems.Add($"{row.Origin}: không có sinh viên mang mã {row.StudentCode}.");
        if (classId is null || studentId is null) return;
        if (sameFaculty != true)
        {
            problems.Add($"{row.Origin}: sinh viên {row.StudentCode} không thuộc Khoa của lớp {row.ClassCode}.");
            return;
        }
        if (oldClassId == classId) return;
        await using var save = delivery.CreateCommand("UPDATE students SET class_id=@class, updated_at=now() WHERE id=@student");
        save.Parameters.AddWithValue("class", classId.Value);
        save.Parameters.AddWithValue("student", studentId.Value);
        await save.ExecuteNonQueryAsync(ct);
        await audit.RecordAsync(delivery.Connection, delivery.Transaction, new(Actor.System, "student.class_received",
            "students", studentId.Value, new { classId = oldClassId }, new { classId }), ct);
    }
}
