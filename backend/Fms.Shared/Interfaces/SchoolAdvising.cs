namespace Fms.Shared.Interfaces;

public sealed record SchoolStudentClass(string Origin, string Code, string FacultyCode, short Cohort);
public sealed record SchoolClassStudent(string Origin, string ClassCode, string StudentCode);
public sealed record SchoolClassAdviser(string Origin, string ClassCode, string StaffCode, DateOnly StartsOn, DateOnly? EndsOn);
public sealed record SchoolCourseResult(string Origin, string SemesterCode, string StudentCode, string CourseCode,
    string ClassCode, decimal Score, bool Passed);
public sealed record SchoolStudentSemester(string Origin, string SemesterCode, string StudentCode, decimal AverageScore,
    short EarnedCredits, short WarningLevel);
public sealed record SchoolStudentStatus(string Origin, string StudentCode, string Status, DateOnly DecidedOn, string SemesterCode);
public sealed record SchoolScholarship(string Origin, string SemesterCode, short Cohort, string Program, short Number,
    string StudentCode, string ClassCode, decimal AverageScore, short ConductScore, string Rank, string? Note);
