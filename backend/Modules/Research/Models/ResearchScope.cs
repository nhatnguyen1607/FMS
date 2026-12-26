using Fms.Shared.Interfaces;

namespace Fms.Research.Models;

/// <summary>
/// The research outputs a person may see besides their own. A null faculty means the whole school. With a department, only
/// outputs of its lecturers; without any right to look at others, only their own.
/// </summary>
internal sealed record ResearchScope(Guid UserId, string Role, Guid? FacultyId, Guid? DepartmentId, bool SeesOthers, bool CanApprove)
{
    internal bool CanExport => Role == "Dean";
    internal bool CanDeclare => Role is "Dean" or "ViceDean" or "DepartmentHead" or "Lecturer";
    internal bool CanVerify => Role == "Secretary";
    internal bool CanRegister => Role is "Lecturer" or "DepartmentHead" or "ViceDean";
    internal bool SeesPlans => SeesOthers && DepartmentId is null;
    internal bool CanEndorse => Role == "ViceDean" && CanApprove;
    internal bool IsDean => Role == "Dean";
    internal bool IsSecretary => Role == "Secretary";

    /// <summary>Returns null when the active role does not work with research.</summary>
    internal static ResearchScope? For(Guid userId, Assignment active) => active switch
    {
        { Role: "Admin" } => new(userId, active.Role, null, null, SeesOthers: true, CanApprove: false),
        { FacultyId: null } => null,
        { Role: "Dean" } or { Role: "ViceDean", Portfolio: "research" } =>
            new(userId, active.Role, active.FacultyId, null, SeesOthers: true, CanApprove: true),
        { Role: "Secretary" } => new(userId, active.Role, active.FacultyId, null, SeesOthers: true, CanApprove: false),
        { Role: "DepartmentHead", DepartmentId: not null } =>
            new(userId, active.Role, active.FacultyId, active.DepartmentId, SeesOthers: true, CanApprove: false),
        { Role: "Lecturer" or "ViceDean" } => new(userId, active.Role, active.FacultyId, null, SeesOthers: false, CanApprove: false),
        _ => null,
    };
}
