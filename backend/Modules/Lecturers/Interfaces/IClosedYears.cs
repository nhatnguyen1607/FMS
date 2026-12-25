using Npgsql;

namespace Fms.Lecturers.Interfaces;

/// <summary>Tells whether the hours of an academic year are closed, so that nothing that counts for them may change.</summary>
public interface IClosedYears
{
    const string Problem = "Năm học này đã chốt giờ nên không thay đổi được nữa.";

    /// <summary>
    /// True when the faculty or one of the lecturers has closed the year. No year can be closed and no approved number can change
    /// before the transaction ends. Call it before locking rows that an <see cref="IRuleFollower"/> writes.
    /// </summary>
    Task<bool> IsClosedAsync(NpgsqlConnection connection, NpgsqlTransaction transaction, short academicYear, Guid? facultyId,
        IReadOnlyCollection<Guid> lecturerIds, CancellationToken ct);
}
