namespace Fms.Teaching.Interfaces;

/// <summary>
/// The timetable of the whole school. Sessions come from the latest data of the training office, or from an approved plan when
/// the office no longer sends the class. Lecturers come from approved plans.
/// </summary>
public interface ILecturerTimetable
{
    /// <summary>The classes a lecturer teaches in a semester according to approved plans.</summary>
    Task<IReadOnlyList<TaughtClass>> ReadAsync(Guid lecturerId, Guid semesterId, CancellationToken ct);

    /// <summary>A class of any faculty with everybody who teaches it.</summary>
    Task<SchoolClass?> FindClassAsync(string classCode, Guid semesterId, CancellationToken ct);

    /// <summary>Every session of the school on a weekday that shares a period with the given ones.</summary>
    Task<IReadOnlyList<SchoolSession>> FindSessionsAsync(Guid semesterId, int weekday, int firstPeriod, int lastPeriod, CancellationToken ct);
}

public sealed record ClassLecturer(Guid Id, string Name);
public sealed record SchoolClass(string ClassCode, string CourseName, IReadOnlyList<ClassLecturer> Lecturers);
public sealed record SchoolSession(SchoolClass Class, WeeklySession Session);
public sealed record TaughtClass(string ClassCode, string CourseName, IReadOnlyList<WeeklySession> Sessions);
public sealed record WeeklySession(int Weekday, int FirstPeriod, int LastPeriod, string Room);
