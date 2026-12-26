namespace Fms.Shared.Interfaces;

/// <summary>Where the data of the school offices comes from. FMS only receives it.</summary>
public interface ISchoolDataSource
{
    /// <summary>Returns null when nothing was sent. Throws <see cref="SchoolDataException"/> when the data has mistakes.</summary>
    Task<SchoolData?> ReadAsync(CancellationToken ct);
}

/// <summary>An empty list means that this kind of data was not sent, so what FMS already has stays.</summary>
public sealed record SchoolData(IReadOnlyList<SchoolFaculty> Faculties, IReadOnlyList<SchoolDepartment> Departments,
    IReadOnlyList<SchoolSemester> Semesters, IReadOnlyList<SchoolCourse> Courses, IReadOnlyList<SchoolLecturer> Lecturers,
    IReadOnlyList<SchoolStudent> Students, IReadOnlyList<SchoolSection> Sections,
    IReadOnlyList<SchoolQuota> Quotas, IReadOnlyList<SchoolMajor> Majors, IReadOnlyList<SchoolProgram> Programs,
    IReadOnlyList<SchoolProgramCourse> ProgramCourses, IReadOnlyList<SchoolProgramOutcome> ProgramOutcomes,
    IReadOnlyList<SchoolStudentClass> StudentClasses, IReadOnlyList<SchoolClassStudent> ClassStudents,
    IReadOnlyList<SchoolClassAdviser> ClassAdvisers, IReadOnlyList<SchoolCourseResult> CourseResults,
    IReadOnlyList<SchoolStudentSemester> StudentSemesters, IReadOnlyList<SchoolStudentStatus> StudentStatuses,
    IReadOnlyList<SchoolScholarship> Scholarships);

// The origin says where a row was read, so a problem can be reported with its place.
public sealed record SchoolFaculty(string Origin, string Code, string Name);

public sealed record SchoolDepartment(string Origin, string Code, string FacultyCode, string Name);

public sealed record SchoolSemester(string Origin, string Code, DateOnly StartsOn, DateOnly EndsOn);

public sealed record SchoolCourse(string Origin, string Code, string DepartmentCode, string Name, short Credits);

public sealed record SchoolLecturer(string Origin, string StaffCode, string Email, string Name, string DepartmentCode,
    string? AcademicRank, string? Degree);

public sealed record SchoolStudent(string Origin, string Code, string FacultyCode, string Name, string? Email);

/// <summary>The sessions are sorted by weekday and period and never overlap.</summary>
public sealed record SchoolSection(string Origin, string SemesterCode, string ClassCode, string CourseCode, int StudentCount,
    string Language, string ClassType, IReadOnlyList<SchoolSession> Sessions);

/// <summary>Weekday 1 is Monday and 7 is Sunday.</summary>
public sealed record SchoolSession(short Weekday, short FirstPeriod, short LastPeriod, string Room);

/// <summary>The yearly hours that the personnel office sets for a lecturer. The year is the first one, 2026 for 2026–2027.</summary>
public sealed record SchoolQuota(string Origin, string StaffCode, short AcademicYear, decimal TeachingQuota, decimal ResearchQuota,
    decimal ReductionHours);

public sealed record SchoolMajor(string Origin, string Code, string FacultyCode, string Name);

/// <summary>The first cohort is the admission year from which the programme applies, until the major gets a newer one.</summary>
public sealed record SchoolProgram(string Origin, string Code, string MajorCode, string Name, short FirstCohort);

public sealed record SchoolProgramCourse(string Origin, string ProgramCode, string CourseCode, string KnowledgeBlock, short? PlannedSemester);

/// <summary>An outcome that graduates of the programme reach (PLO).</summary>
public sealed record SchoolProgramOutcome(string Origin, string ProgramCode, string Code, string Content);

/// <summary>The data has mistakes, so none of it may be saved.</summary>
public sealed class SchoolDataException(IReadOnlyList<string> problems) : Exception(Describe(problems))
{
    private const int MostShown = 20;

    public IReadOnlyList<string> Problems => problems;

    public static void ThrowIfAny(IReadOnlyList<string> problems)
    {
        if (problems.Count > 0) throw new SchoolDataException(problems);
    }

    private static string Describe(IReadOnlyList<string> problems) =>
        string.Join(Environment.NewLine, problems.Take(MostShown)) +
        (problems.Count > MostShown ? $"{Environment.NewLine}… và {problems.Count - MostShown} lỗi khác." : "");
}
