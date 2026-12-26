using Fms.Shared.Infrastructure;
using Fms.Shared.Interfaces;
using Npgsql;

namespace Fms.Advising.Models;

internal sealed record AdvisingScope(Guid Person, Assignment Active)
{
    internal const string ActivePeriod = $"daterange(a.starts_on, a.ends_on, '[]') @> {VietnamDate.Today}";
    internal const string CurrentAdviser = $"""
        LEFT JOIN class_advisers a ON a.class_id=c.id
            AND {ActivePeriod}
        LEFT JOIN users adviser ON adviser.id=a.lecturer_id
        """;
    internal const string Classes = """
        (@role='Admin' OR (c.faculty_id=@faculty AND CASE @role
            WHEN 'Lecturer' THEN a.lecturer_id=@person
            WHEN 'DepartmentHead' THEN adviser.department_id=@department
            ELSE true END))
        """;
    internal const string Studying = "s.study_status='STUDYING'";
    internal const string StudentSource = $"""
        FROM students s LEFT JOIN student_classes c ON c.id=s.class_id
        {CurrentAdviser}
        """;
    internal const string Students = "(s.faculty_id=@faculty AND (@role<>'Lecturer' OR a.lecturer_id=@person))";
    internal const string VisibleDistribution = "(count(*)>1 OR @role<>'DepartmentHead')";
    internal const string Grades = "(d.faculty_id=@faculty AND (@role<>'DepartmentHead' OR d.id=@department))";

    internal string Role => Active.Role;
    internal void Add(NpgsqlCommand command)
    {
        command.Parameters.AddWithValue("person", Person);
        command.Parameters.AddWithValue("role", Role);
        Sql.AddId(command, "faculty", Active.FacultyId);
        Sql.AddId(command, "department", Active.DepartmentId);
    }
}
