using Fms.Shared.Interfaces;

namespace Fms.Lecturers.Models;

/// <summary>Everybody in a faculty may read its numbers. The Secretary enters them and the Dean approves them.</summary>
internal sealed record RuleScope(Guid? FacultyId, bool CanEdit, bool CanApprove)
{
    /// <summary>A null faculty means that the person may choose one.</summary>
    internal static RuleScope? For(Assignment active) => active switch
    {
        { Role: "Admin" } => new(null, false, false),
        { FacultyId: null } => null,
        _ => new(active.FacultyId, active.Role == "Secretary", active.Role == "Dean"),
    };
}

/// <summary>Quotas are only for the person and the Dean (NFR-SEC-01). A department head sees missing hours and nothing else.</summary>
internal sealed record WorkloadScope(Guid FacultyId, Guid? DepartmentId, bool SeesNumbers)
{
    internal bool CanExport => SeesNumbers;

    /// <summary>Returns null when the active role may not look at other people.</summary>
    internal static WorkloadScope? For(Assignment active) => active switch
    {
        { Role: "Dean", FacultyId: { } faculty } => new(faculty, null, SeesNumbers: true),
        { Role: "DepartmentHead", FacultyId: { } faculty, DepartmentId: { } department } => new(faculty, department, SeesNumbers: false),
        _ => null,
    };

    internal static bool HasOwnWorkload(Assignment active) => active.Role is "Dean" or "ViceDean" or "DepartmentHead" or "Lecturer";
}
