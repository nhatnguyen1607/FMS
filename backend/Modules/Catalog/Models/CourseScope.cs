using Fms.Shared.Interfaces;

namespace Fms.Catalog.Models;

/// <summary>The courses a person may see. A null faculty means the whole school.</summary>
internal sealed record CourseScope(Guid? FacultyId, Guid? DepartmentId, bool CanChange)
{
    /// <summary>Returns null when the active role does not work with courses.</summary>
    internal static CourseScope? For(Assignment active) => active switch
    {
        { Role: "Admin" } => new(null, null, false),
        { Role: "Secretary", FacultyId: not null } => new(active.FacultyId, null, true),
        { Role: "Dean", FacultyId: not null } => new(active.FacultyId, null, false),
        { Role: "ViceDean", Portfolio: "training", FacultyId: not null } => new(active.FacultyId, null, false),
        { Role: "DepartmentHead", FacultyId: not null, DepartmentId: not null } => new(active.FacultyId, active.DepartmentId, false),
        _ => null,
    };
}
