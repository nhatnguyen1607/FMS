namespace Fms.Shared.Interfaces;

public interface ICurrentUser
{
    Guid Id { get; }
    string Name { get; }
    bool IsSuperAdmin { get; }
    Assignment? Active { get; }
}

public sealed record Assignment(Guid Id, Guid FacultyId, string FacultyName, string Role, string? Department, string? Portfolio);
