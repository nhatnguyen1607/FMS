using Fms.Shared.Infrastructure;
using Fms.Teaching.Interfaces;
using Npgsql;

namespace Fms.EOffice.Interfaces;

/// <summary>What takes place on one day: the school timetable with class changes.</summary>
public interface IClassDay
{
    /// <summary>Changes onto the same day wait for each other. Take the lock in the change transaction before reading.</summary>
    Task HoldAsync(Change change, DateOnly day);
    Task<ClassDay> ReadAsync(NpgsqlConnection connection, NpgsqlTransaction transaction, DateOnly day, int firstPeriod, int lastPeriod, CancellationToken ct);
}

public sealed record ClassDay(IReadOnlyList<DatedClass> Certain, IReadOnlyList<DatedClass> Waiting);
public sealed record DatedClass(SchoolClass Class, string Room, int FirstPeriod, int LastPeriod);
