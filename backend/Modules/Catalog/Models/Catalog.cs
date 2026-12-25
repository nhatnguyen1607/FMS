namespace Fms.Catalog.Models;

internal sealed record Semester(Guid Id, string Code, short AcademicYear, DateOnly StartsOn, DateOnly EndsOn);

internal sealed record CourseContent(string Code, string Name, short Credits, Guid? MajorId);

internal sealed record Course(Guid Id, string Code, string Name, short Credits, Guid DepartmentId, string DepartmentName,
    Guid FacultyId, string FacultyName, Guid? MajorId, string? MajorName);

internal sealed record CoursePage(List<Course> Items, int Total, int Page, int PageSize);

internal sealed record PlaceOption(Guid Id, string Name, Guid FacultyId);

internal sealed record CourseOptions(List<PlaceOption> Departments, List<PlaceOption> Majors);
