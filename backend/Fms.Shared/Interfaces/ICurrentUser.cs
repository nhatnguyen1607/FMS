namespace Fms.Shared.Interfaces;

public interface ICurrentUser
{
    Guid Id { get; }
    string Name { get; }
    Assignment Active { get; }
}

public sealed record Assignment(Guid Id, string Role, Guid? FacultyId, string? FacultyName,
    Guid? DepartmentId, string? DepartmentName, string? Portfolio);
