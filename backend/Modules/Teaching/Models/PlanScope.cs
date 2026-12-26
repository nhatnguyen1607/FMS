using Fms.Shared.Interfaces;

namespace Fms.Teaching.Models;

/// <summary>The plans a person may see and what they may do with them. A null faculty means the whole school.</summary>
internal sealed record PlanScope(Guid? FacultyId, Guid? DepartmentId, string Role)
{
    internal static readonly PlanScope WholeSchool = new(null, null, "Admin");

    internal bool CanExport => Role is "Dean" or "Secretary";
    internal bool CanOpen => Role == "Secretary";
    internal bool CanAssign => Role == "DepartmentHead";
    internal bool CanReview => Role == "Dean";

    /// <summary>Missing hours are only for the lecturer, the head of their department and the Dean.</summary>
    internal bool SeesMissingHours(bool lecturerIsInDepartment) => CanReview || (CanAssign && lecturerIsInDepartment);

    /// <summary>Returns null when the active role does not work with teaching plans.</summary>
    internal static PlanScope? For(Assignment active) => active switch
    {
        { Role: "Admin" } => WholeSchool,
        { Role: "Dean" or "Secretary", FacultyId: not null } => new(active.FacultyId, null, active.Role),
        { Role: "ViceDean", Portfolio: "training", FacultyId: not null } => new(active.FacultyId, null, active.Role),
        { Role: "DepartmentHead", FacultyId: not null, DepartmentId: not null } => new(active.FacultyId, active.DepartmentId, active.Role),
        _ => null,
    };

    internal static bool HasOwnTeaching(Assignment active) =>
        active is { Role: "Dean" or "DepartmentHead" or "Lecturer" } or { Role: "ViceDean", Portfolio: "training" };
}
