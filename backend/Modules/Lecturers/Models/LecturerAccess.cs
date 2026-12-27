using Fms.Shared.Interfaces;

namespace Fms.Lecturers.Models;

/// <summary>The part of the school a viewer may see. Only the own profile is looked up in the whole school, with a null faculty.</summary>
internal sealed record LecturerScope(Guid? FacultyId, Guid? DepartmentId, bool CanExport = false)
{
    internal static readonly LecturerScope WholeSchool = new(null, null);

    /// <summary>Returns null when the active role may not look at other people.</summary>
    internal static LecturerScope? For(Assignment active) => active.Role switch
    {
        "Dean" or "ViceDean" or "Secretary" when active.FacultyId is not null => new(active.FacultyId, null, active.Role is "Dean" or "Secretary"),
        "DepartmentHead" when active is { FacultyId: not null, DepartmentId: not null } => new(active.FacultyId, active.DepartmentId),
        _ => null,
    };
}

/// <summary>What the caller may do with a profile they may read.</summary>
internal sealed record LecturerAccess(LecturerScope Scope, bool CanEdit);
