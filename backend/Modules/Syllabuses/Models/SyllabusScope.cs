using Fms.Shared.Interfaces;

namespace Fms.Syllabuses.Models;

/// <summary>
/// The courses whose syllabuses a person may see. A null faculty means the whole school. A lecturer sees the courses they teach,
/// in whatever department these are.
/// </summary>
internal sealed record SyllabusScope(string Role, Guid? FacultyId, Guid? DepartmentId, IReadOnlyList<Guid>? CourseIds)
{
    internal bool CanWrite => Role is "Lecturer" or "DepartmentHead";
    internal bool CanReview => Role is "DepartmentHead" or "ViceDean" or "Dean";

    internal static bool CanExport(Assignment active) => active.Role == "Secretary";

    /// <summary>Returns null when the active role does not work with syllabuses. The taught courses only matter for a lecturer.</summary>
    internal static async Task<SyllabusScope?> ForAsync(Assignment active, Func<Task<IReadOnlyList<Guid>>> readTaughtCourses) => active switch
    {
        { Role: "Admin" } => new(active.Role, null, null, null),
        { FacultyId: null } => null,
        { Role: "Dean" or "Secretary" } or { Role: "ViceDean", Portfolio: "training" } => new(active.Role, active.FacultyId, null, null),
        { Role: "DepartmentHead", DepartmentId: not null } => new(active.Role, active.FacultyId, active.DepartmentId, null),
        { Role: "Lecturer" } => new(active.Role, null, null, await readTaughtCourses()),
        _ => null,
    };
}
