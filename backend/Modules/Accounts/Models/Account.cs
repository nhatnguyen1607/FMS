using Fms.Shared.Interfaces;

namespace Fms.Accounts.Models;

internal record AccountSession(Guid Id, string Name, string? Email, Assignment[] Assignments, Assignment ActiveAssignment) : ICurrentUser
{
    Assignment ICurrentUser.Active => ActiveAssignment;
}

internal record AccountProfile(Guid Id, string Name, string? Email, string? StaffCode,
    string? FacultyName, string? DepartmentName, List<ProfileAssignment> Assignments);

internal record ProfileAssignment(Guid Id, string Role, Guid? FacultyId, string? FacultyName,
    Guid? DepartmentId, string? DepartmentName, string? Portfolio, DateTime GrantedAt, string? GrantedBy)
{
    internal ProfileAssignment(Assignment assignment, DateTime grantedAt, string? grantedBy)
        : this(assignment.Id, assignment.Role, assignment.FacultyId, assignment.FacultyName, assignment.DepartmentId,
            assignment.DepartmentName, assignment.Portfolio, grantedAt, grantedBy)
    { }
}

internal record ManagedAccount(Guid Id, string Name, string? Email, string? StaffCode, string Status,
    Guid? DepartmentId, bool AssignedElsewhere, bool NoLongerReceived, List<Assignment> Assignments);

internal record UserPage(List<ManagedAccount> Items, int Total, int Page, int PageSize);

internal record StatusRequest(string? Status);

/// <summary>For a Lecturer the department is where the person works. Only a DepartmentHead's assignment stores it.</summary>
internal record GrantRequest(string? Role, Guid? FacultyId, Guid? DepartmentId, string? Portfolio);
