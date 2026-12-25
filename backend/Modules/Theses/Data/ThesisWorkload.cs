using Fms.Lecturers.Interfaces;
using Fms.Shared.Infrastructure;
using Fms.Theses.Models;
using Npgsql;

namespace Fms.Theses.Data;

/// <summary>Brings defended theses to the yearly hours of their supervisors, whether the student passed or not.</summary>
internal sealed class ThesisWorkload(ITeachingStandards standards) : IWorkloadSource
{
    public WorkloadPart Part => WorkloadPart.Thesis;

    public async Task<IReadOnlyList<WorkloadItem>> ReadAsync(NpgsqlConnection connection, IReadOnlyCollection<Guid> lecturerIds,
        short academicYear, CancellationToken ct)
    {
        await using var command = new NpgsqlCommand($"""
            SELECT t.supervisor_id,t.id,t.title_vi,sem.code,st.full_name,d.faculty_id
            FROM theses t JOIN departments d ON d.id=t.department_id JOIN semesters sem ON sem.id=t.semester_id JOIN students st ON st.id=t.student_id
            WHERE t.supervisor_id=ANY(@lecturers) AND sem.academic_year=@year AND {ThesesSql.HasScores} ORDER BY sem.code,st.student_code,t.id
            """, connection);
        command.Parameters.AddWithValue("lecturers", lecturerIds.ToArray());
        command.Parameters.AddWithValue("year", academicYear);
        var theses = await Sql.ReadAllAsync(command, reader => (Supervisor: reader.GetGuid(0), Id: reader.GetGuid(1), Title: reader.GetString(2),
            Semester: reader.GetString(3), Student: reader.GetString(4), Faculty: reader.GetGuid(5)), ct);

        var hoursOf = new Dictionary<Guid, decimal?>();
        foreach (var faculty in theses.Select(thesis => thesis.Faculty).Distinct())
            hoursOf.Add(faculty, (await standards.ReadCoefficientsAsync(connection, faculty, academicYear, ct))
                .FirstOrDefault(item => item.Code == RuleCodes.ThesisHours)?.Value);
        return [.. theses.Select(thesis => new WorkloadItem(thesis.Supervisor, thesis.Id, thesis.Title,
            $"Học kỳ {thesis.Semester[^1]} · {thesis.Student}", hoursOf[thesis.Faculty], hoursOf[thesis.Faculty] is null ? [RuleCodes.ThesisHours] : []))];
    }

    public async Task<string?> DescribeOpenWorkAsync(NpgsqlConnection connection, Guid facultyId, IReadOnlyCollection<Guid> lecturerIds,
        short academicYear, CancellationToken ct)
    {
        await using var command = new NpgsqlCommand($"""
            SELECT count(*) FROM theses t JOIN departments d ON d.id=t.department_id JOIN semesters sem ON sem.id=t.semester_id
            WHERE sem.academic_year=@year AND t.status='{ThesisStatus.InProgress}' AND (d.faculty_id=@faculty OR t.supervisor_id=ANY(@lecturers))
            """, connection);
        command.Parameters.AddWithValue("year", academicYear);
        command.Parameters.AddWithValue("faculty", facultyId);
        command.Parameters.AddWithValue("lecturers", lecturerIds.ToArray());
        return await command.ExecuteScalarAsync(ct) is long and > 0 and var open ? $"{open} khóa luận chưa có kết quả." : null;
    }
}
