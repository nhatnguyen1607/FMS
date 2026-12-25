using Fms.Shared.Infrastructure;

namespace Fms.Lecturers.Interfaces;

/// <summary>A module that stores results of the approved numbers and has to work them out again when the numbers change.</summary>
public interface IRuleFollower
{
    /// <summary>Runs inside the change that saved or approved the numbers of the faculty.</summary>
    Task ApplyAsync(Change change, Guid facultyId, short academicYear);
}
