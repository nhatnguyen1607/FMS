namespace Fms.Lecturers.Models;

internal record Lecturer(Guid Id, string Name, string? Email, string? StaffCode, string[] Faculties,
    string[] Departments, string[] Roles, string? AcademicRank, string? Degree);

internal sealed record LecturerPage(List<Lecturer> Items, int Total, int Page, int PageSize);

internal sealed record LecturerProfile : Lecturer
{
    internal LecturerProfile(Lecturer lecturer, string? researchInterests, List<Qualification> qualifications, LecturerAccess access)
        : base(lecturer)
    {
        ResearchInterests = researchInterests;
        Qualifications = qualifications;
        CanEdit = access.CanEdit;
        CanEditTitles = access.CanEditTitles;
    }

    public string? ResearchInterests { get; }
    public List<Qualification> Qualifications { get; }
    public bool CanEdit { get; }
    public bool CanEditTitles { get; }
}

internal sealed record Titles(string? AcademicRank, string? Degree)
{
    internal static bool IsAcademicRank(string value) => value is "GS" or "PGS";
    internal static bool IsDegree(string value) => value is "TSKH" or "TS" or "THS" or "CN";
}

internal sealed record QualificationContent(string Kind, string Title, string? FieldOfStudy, string Issuer, short IssuedYear);

internal sealed record Qualification(Guid Id, string Kind, string Title, string? FieldOfStudy, string Issuer, short IssuedYear)
{
    internal Qualification(Guid id, QualificationContent content)
        : this(id, content.Kind, content.Title, content.FieldOfStudy, content.Issuer, content.IssuedYear)
    { }
}

internal sealed record DepartmentOption(Guid Id, string Name, Guid FacultyId, string FacultyName);
