namespace Fms.Lecturers.Models;

/// <summary>One number. Only the size coefficient has bounds, and a missing bound is open.</summary>
internal sealed record RuleValue(string Code, decimal? Min, decimal? Max, decimal Value);

internal sealed record FacultyRule(RuleValue Rule, DateTimeOffset? ApprovedAt, string? ApprovedBy);

/// <summary>The numbers of a faculty for one year. The version is null as long as nothing was entered.</summary>
internal sealed record RuleSheet(Guid FacultyId, short AcademicYear, DateTimeOffset? Version, List<FacultyRule> Rules, bool IsClosed,
    bool CanEdit, bool CanApprove);
