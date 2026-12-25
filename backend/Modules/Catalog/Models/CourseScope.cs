using Fms.Shared.Interfaces;

namespace Fms.Catalog.Models;

/// <summary>The courses a person may see. A null faculty means the whole school.</summary>
internal sealed record CourseScope(Guid? FacultyId, Guid? DepartmentId)
{
    /// <summary>Returns null when the active role does not work with courses.</summary>
    internal static CourseScope? For(Assignment active) => active switch
    {
        { Role: "Admin" } => new(null, null),
        { Role: "Dean" or "Secretary", FacultyId: not null } => new(active.FacultyId, null),
        { Role: "ViceDean", Portfolio: "training", FacultyId: not null } => new(active.FacultyId, null),
        { Role: "DepartmentHead", FacultyId: not null, DepartmentId: not null } => new(active.FacultyId, active.DepartmentId),
        _ => null,
    };
}
