using Fms.Lecturers.Interfaces;
using Fms.Shared.Infrastructure;
using Fms.Teaching.Models;
using Npgsql;

namespace Fms.Teaching.Data;

/// <summary>Brings the classes of approved plans to the yearly hours, and keeps their hours equal to the approved coefficients.</summary>
internal sealed class TeachingWorkload(ITeachingStandards standards, HoursKeeper hours) : IWorkloadSource, IRuleFollower
{
    private sealed record TaughtClass(Guid LecturerId, Guid SectionId, string Title, string SemesterCode, short Credits, int Students,
        string Language, decimal? Hours, Guid FacultyId);

    public WorkloadPart Part => WorkloadPart.Teaching;

    public async Task<IReadOnlyList<WorkloadItem>> ReadAsync(NpgsqlConnection connection, IReadOnlyCollection<Guid> lecturerIds,
        short academicYear, CancellationToken ct)
    {
        await using var command = new NpgsqlCommand($"""
            SELECT a.lecturer_id,s.id,s.class_code || ' · ' || c.name,sem.code,c.credits,s.student_count,s.language,a.converted_hours,d.faculty_id
            FROM teaching_assignments a JOIN course_sections s ON s.id=a.section_id JOIN courses c ON c.id=s.course_id
            JOIN teaching_plans p ON p.id=s.plan_id JOIN departments d ON d.id=p.department_id JOIN semesters sem ON sem.id=p.semester_id
            WHERE a.lecturer_id=ANY(@lecturers) AND a.teaching_role='MAIN' AND sem.academic_year=@year AND p.status='{PlanStatus.Approved}'
            ORDER BY sem.code,s.class_code,s.id
            """, connection);
        command.Parameters.AddWithValue("lecturers", lecturerIds.ToArray());
        command.Parameters.AddWithValue("year", academicYear);
        var classes = await Sql.ReadAllAsync(command, reader => new TaughtClass(reader.GetGuid(0), reader.GetGuid(1), reader.GetString(2),
            reader.GetString(3), reader.GetInt16(4), reader.GetInt32(5), reader.GetString(6), Sql.ReadValue<decimal>(reader, 7), reader.GetGuid(8)), ct);

        var coefficients = new Dictionary<Guid, IReadOnlyList<Coefficient>>();
        foreach (var faculty in classes.Select(taught => taught.FacultyId).Distinct())
            coefficients.Add(faculty, await standards.ReadCoefficientsAsync(connection, faculty, academicYear, ct));
        return [.. classes.Select(taught => new WorkloadItem(taught.LecturerId, taught.SectionId, taught.Title,
            $"Học kỳ {taught.SemesterCode[^1]} · {taught.Credits} tín chỉ · {taught.Students} sinh viên", taught.Hours, taught.Hours is not null ? []
                : ConvertedHours.FindMissing(coefficients[taught.FacultyId], taught.Credits, taught.Students, taught.Language)))];
    }

    /// <summary>
    /// A plan that never got a class cannot be approved and adds no hours, so it does not count. A class that the training office sent
    /// and that is in no plan does, because its hours would be lost.
    /// </summary>
    public async Task<string?> DescribeOpenWorkAsync(NpgsqlConnection connection, Guid facultyId, IReadOnlyCollection<Guid> lecturerIds,
        short academicYear, CancellationToken ct)
    {
        await using var command = new NpgsqlCommand($"""
            SELECT (SELECT count(*) FROM teaching_plans p JOIN departments d ON d.id=p.department_id JOIN semesters sem ON sem.id=p.semester_id
            WHERE sem.academic_year=@year AND p.status<>'{PlanStatus.Approved}' AND EXISTS (SELECT 1 FROM course_sections s
                LEFT JOIN teaching_assignments a ON a.section_id=s.id
                WHERE s.plan_id=p.id AND (d.faculty_id=@faculty OR a.lecturer_id=ANY(@lecturers)))),
                (SELECT count(*) FROM received_sections r JOIN semesters sem ON sem.id=r.semester_id JOIN courses c ON c.id=r.course_id
                JOIN departments d ON d.id=c.department_id WHERE sem.academic_year=@year AND d.faculty_id=@faculty AND NOT EXISTS (
                    SELECT 1 FROM course_sections s JOIN teaching_plans p ON p.id=s.plan_id
                    WHERE p.semester_id=r.semester_id AND s.class_code=r.class_code))
            """, connection);
        command.Parameters.AddWithValue("year", academicYear);
        command.Parameters.AddWithValue("faculty", facultyId);
        command.Parameters.AddWithValue("lecturers", lecturerIds.ToArray());
        var (plans, classes) = (await Sql.ReadAllAsync(command, reader => (reader.GetInt64(0), reader.GetInt64(1)), ct)).Single();
        string[] problems =
        [
            .. plans > 0 ? [$"{plans} bản phân công giảng dạy chưa được duyệt."] : Array.Empty<string>(),
            .. classes > 0 ? [$"{classes} lớp học phần chưa có trong bản phân công nào."] : Array.Empty<string>(),
        ];
        return problems.Length > 0 ? string.Join(' ', problems) : null;
    }

    public async Task ApplyAsync(Change change, Guid facultyId, short academicYear)
    {
        await using var command = change.CreateCommand("""
            SELECT p.id,p.status,p.department_id,d.faculty_id,p.semester_id,sem.academic_year,p.updated_at
            FROM teaching_plans p JOIN departments d ON d.id=p.department_id JOIN semesters sem ON sem.id=p.semester_id
            WHERE d.faculty_id=@faculty AND sem.academic_year=@year ORDER BY p.id
            """);
        command.Parameters.AddWithValue("faculty", facultyId);
        command.Parameters.AddWithValue("year", academicYear);
        var plans = await Sql.ReadAllAsync(command, PlanLock.Read, change.Ct);
        foreach (var plan in plans) await hours.RefreshAsync(change.Connection, change.Transaction, plan, change.Ct);
    }
}
