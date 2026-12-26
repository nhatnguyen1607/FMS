using Npgsql;

namespace Fms.EOffice.Interfaces;

/// <summary>Bookings of rooms that are no classes. The module that keeps them implements this.</summary>
public interface IRoomBookings
{
    Task<IReadOnlyList<RoomBooking>> FindAsync(NpgsqlConnection connection, NpgsqlTransaction transaction, DateOnly day, int firstPeriod, int lastPeriod, CancellationToken ct);
}

public sealed record RoomBooking(string Room, Guid BookedBy, int FirstPeriod, int LastPeriod, bool Approved);

public static class RoomCode
{
    public static bool IsSame(string one, string other) => string.Equals(WithoutSpaces(one), WithoutSpaces(other), StringComparison.OrdinalIgnoreCase);

    public static string WithoutSpaces(string code) => code.Replace(" ", "");
}
