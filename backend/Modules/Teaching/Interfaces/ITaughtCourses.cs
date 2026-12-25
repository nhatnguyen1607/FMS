namespace Fms.Teaching.Interfaces;

public interface ITaughtCourses
{
    /// <summary>The courses a lecturer teaches according to the approved plans of any semester.</summary>
    Task<IReadOnlyList<Guid>> ReadAsync(Guid lecturerId, CancellationToken ct);
}
