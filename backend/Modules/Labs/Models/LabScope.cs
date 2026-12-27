using Fms.Shared.Infrastructure;
using Fms.Shared.Interfaces;
using Npgsql;

namespace Fms.Labs.Models;

internal sealed record LabScope(Guid Person, Assignment Active)
{
    internal const string Rooms = "(@role='Admin' OR r.faculty_id=@faculty)";
    internal const string Bookings = $"""
        ({Rooms} AND CASE @role WHEN 'Admin' THEN false
            WHEN 'Lecturer' THEN b.booked_by=@person
            WHEN 'DepartmentHead' THEN b.booked_by=@person OR b.department_id=@department
            ELSE true END)
        """;
    internal const string Reports = $"""
        ({Rooms} AND (@role NOT IN ('Lecturer','DepartmentHead') OR p.reported_by=@person))
        """;

    internal string Role => Active.Role;
    internal Guid? Faculty => Active.FacultyId;
    internal bool Allowed => Role is "Admin" or "Dean" or "DepartmentHead" or "Lecturer" or "Secretary"
        || Role == "ViceDean" && Active.Portfolio == "facilities";

    internal void Add(NpgsqlCommand command)
    {
        command.Parameters.AddWithValue("person", Person);
        command.Parameters.AddWithValue("role", Role);
        Sql.AddId(command, "faculty", Faculty);
        Sql.AddId(command, "department", Active.DepartmentId);
    }
}
