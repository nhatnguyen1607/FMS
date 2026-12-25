namespace Fms.Lecturers.Interfaces;

/// <summary>The one faculty that counts the hours of a person, as SQL.</summary>
public static class HomeFaculty
{
    public const string AcademicRoles = "('Dean','ViceDean','DepartmentHead','Lecturer')";

    /// <summary>The department that the school sent decides. Somebody without one belongs to the faculty of their oldest academic role.</summary>
    public static string Of(string person) => $"""
        coalesce((SELECT workplace.faculty_id FROM users home JOIN departments workplace ON workplace.id=home.department_id WHERE home.id={person}),
            (SELECT held.faculty_id FROM assignments held WHERE held.user_id={person} AND held.role IN {AcademicRoles}
                ORDER BY held.created_at,held.id LIMIT 1))
        """;
}
