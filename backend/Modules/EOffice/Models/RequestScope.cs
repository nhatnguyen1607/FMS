using Fms.Shared.Infrastructure;
using Fms.Shared.Interfaces;
using Npgsql;

namespace Fms.EOffice.Models;

internal sealed record RequestScope(Guid Person, Assignment Active)
{
    internal const string Submitted = "EXISTS (SELECT 1 FROM request_steps WHERE request_id=r.id)";
    internal const string Visible = $"""
        CASE @role
            WHEN 'Lecturer' THEN r.created_by=@person
            WHEN 'DepartmentHead' THEN r.created_by=@person OR (r.department_id=@department AND {Submitted})
            WHEN 'Secretary' THEN r.faculty_id=@faculty AND (r.kind='REFERRAL' OR {Submitted})
            WHEN 'Dean' THEN r.faculty_id=@faculty AND {Submitted}
            WHEN 'ViceDean' THEN r.faculty_id=@faculty AND @delegated AND {Submitted}
            WHEN 'Admin' THEN {Submitted}
            ELSE false
        END
        """;

    internal string Role => Active.Role;
    internal Guid? Faculty => Active.FacultyId;
    internal Guid? Department => Active.DepartmentId;
    internal bool CanWriteClasses => Role is "Lecturer" or "DepartmentHead";
    internal bool CanCreate => CanWriteClasses || Role == "Secretary";
    internal bool CanReview => Role is "Dean" or "ViceDean" or "DepartmentHead";

    internal void Add(NpgsqlCommand command, bool delegated = false)
    {
        command.Parameters.AddWithValue("person", Person);
        command.Parameters.AddWithValue("role", Role);
        Sql.AddId(command, "faculty", Faculty);
        Sql.AddId(command, "department", Department);
        command.Parameters.AddWithValue("delegated", delegated);
    }
}
