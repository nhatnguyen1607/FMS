using Fms.Shared.Interfaces;

namespace Fms.Accounts.Models;

internal record Account(Guid Id, string Username, string Name, string? Email, string? PasswordHash, bool IsSuperAdmin, bool IsSample);

internal record AccountSession(Account Account, Assignment[] Assignments, Assignment? Active) : ICurrentUser
{
    public Guid Id => Account.Id;
    public string Name => Account.Name;
    public bool IsSuperAdmin => Account.IsSuperAdmin;
}

internal record GrantRequest(string? Login, Guid FacultyId, string? Role, string? Department, string? Portfolio);
internal enum GrantResult { Added, Duplicate, FacultyMissing }
