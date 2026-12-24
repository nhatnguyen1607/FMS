using Fms.Shared.Interfaces;

namespace Fms.Accounts.Models;

internal record AccountSession(Guid Id, string Name, string? Email, Assignment[] Assignments, Assignment ActiveAssignment) : ICurrentUser
{
    Assignment ICurrentUser.Active => ActiveAssignment;
}

internal record ManagedAccount(Guid Id, string Name, string? Email, string? StaffCode, string Status,
    Guid? DepartmentId, bool AssignedElsewhere, List<Assignment> Assignments);

internal record GrantRequest(Guid UserId, string? Role, Guid? FacultyId, Guid? DepartmentId, string? Portfolio);
