namespace Fms.Catalog.Models;

/// <summary>LastCohort is the year before the major gets a newer programme, and null while there is none.</summary>
internal sealed record ProgramSummary(Guid Id, string Code, string Name, string MajorName, Guid FacultyId, string FacultyName,
    short FirstCohort, short? LastCohort, int Courses, int Outcomes);

internal sealed record PlannedCourse(string Code, string Name, short Credits, string DepartmentName, string KnowledgeBlock, short? PlannedSemester);

internal sealed record ProgramOutcome(string Code, string Content);

internal sealed record ProgramDetail(ProgramSummary Program, IReadOnlyList<PlannedCourse> Courses, IReadOnlyList<ProgramOutcome> Outcomes);
