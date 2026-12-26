namespace Fms.Teaching.Interfaces;

public interface ILecturerTimetable
{
    /// <summary>The classes a lecturer teaches in a semester according to approved plans.</summary>
    Task<IReadOnlyList<TaughtClass>> ReadAsync(Guid lecturerId, Guid semesterId, CancellationToken ct);

    /// <summary>Everybody who teaches a class according to approved plans, also from another faculty.</summary>
    Task<IReadOnlyList<ClassLecturer>> FindLecturersAsync(string classCode, Guid semesterId, CancellationToken ct);
}

public sealed record ClassLecturer(Guid Id, string Name);
public sealed record TaughtClass(string ClassCode, string CourseName, IReadOnlyList<WeeklySession> Sessions);
public sealed record WeeklySession(int Weekday, int FirstPeriod, int LastPeriod, string Room);
