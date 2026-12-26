namespace Fms.Shared.Interfaces;

public interface ICurrentUser
{
    Guid Id { get; }
    string Name { get; }
    Assignment Active { get; }
}

/// <summary><c>ActingUntil</c> is the last day of a role that belongs to another person and was passed on for some days.</summary>
public sealed record Assignment(Guid Id, string Role, Guid? FacultyId, string? FacultyName,
    Guid? DepartmentId, string? DepartmentName, string? Portfolio, DateOnly? ActingUntil = null)
{
    /// <summary>The own role of a Dean. What cannot be undone or passes the right on stays with that person.</summary>
    public bool IsDeanInPerson => Role == "Dean" && ActingUntil is null;
}
