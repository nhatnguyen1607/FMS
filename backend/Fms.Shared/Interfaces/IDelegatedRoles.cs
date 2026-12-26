namespace Fms.Shared.Interfaces;

/// <summary>A module that lets somebody act in the role of another person for some days names those roles here.</summary>
public interface IDelegatedRoles
{
    /// <summary>The roles that hold today. Each has <see cref="Assignment.ActingUntil"/>.</summary>
    Task<IReadOnlyList<Assignment>> FindAsync(Guid userId, CancellationToken ct);
}
