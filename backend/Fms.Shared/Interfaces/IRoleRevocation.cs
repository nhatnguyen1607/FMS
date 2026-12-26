using Npgsql;

namespace Fms.Shared.Interfaces;

/// <summary>A module that keeps rights which depend on somebody's role ends them here.</summary>
public interface IRoleRevocation
{
    /// <summary>Runs after the role is taken away, inside the same transaction.</summary>
    Task HandleAsync(NpgsqlConnection connection, NpgsqlTransaction transaction, Actor actor, RevokedRole revoked, CancellationToken ct);
}

public sealed record RevokedRole(Guid UserId, string Role, Guid? FacultyId);
