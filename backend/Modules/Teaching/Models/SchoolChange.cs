namespace Fms.Teaching.Models;

/// <summary>
/// A section that differs between a plan and the latest data of the training office. The sessions are the new timetable, or null
/// when the timetable is the same or the section is gone.
/// </summary>
internal sealed record SchoolChange(string ClassCode, string Kind, IReadOnlyList<Session>? Sessions)
{
    internal const string Added = "ADDED";
    internal const string Changed = "CHANGED";
    internal const string Removed = "REMOVED";
}
