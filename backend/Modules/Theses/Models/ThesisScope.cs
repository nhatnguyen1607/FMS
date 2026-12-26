using Fms.Shared.Interfaces;

namespace Fms.Theses.Models;

/// <summary>
/// The theses and councils a person may see. A null faculty means the whole school. With a person, only what belongs to the
/// department or involves that person is visible.
/// </summary>
internal sealed record ThesisScope(Guid UserId, string Role, Guid? FacultyId, Guid? DepartmentId, Guid? PersonId)
{
    internal bool CanExport => Role is "Dean" or "Secretary";
    internal bool CanRegister => Role is "Secretary" or "DepartmentHead";
    internal bool IsSecretary => Role == "Secretary";
    internal bool IsHead => Role == "DepartmentHead";
    internal bool CanReview => Role == "Dean";
    internal bool CanTeach => Role is "Dean" or "ViceDean" or "DepartmentHead" or "Lecturer";

    internal bool Leads(Guid departmentId) => IsHead && DepartmentId == departmentId;
    internal bool ManagesTopicsOf(Guid departmentId) => IsSecretary || Leads(departmentId);

    /// <summary>Returns null when the active role does not work with theses.</summary>
    internal static ThesisScope? For(Guid userId, Assignment active) => active switch
    {
        { Role: "Admin" } => new(userId, active.Role, null, null, null),
        { FacultyId: null } => null,
        { Role: "Dean" or "Secretary" } or { Role: "ViceDean", Portfolio: "training" } => new(userId, active.Role, active.FacultyId, null, null),
        { Role: "DepartmentHead", DepartmentId: not null } => new(userId, active.Role, active.FacultyId, active.DepartmentId, userId),
        { Role: "Lecturer" } => new(userId, active.Role, active.FacultyId, null, userId),
        _ => null,
    };
}
