using System.Globalization;

namespace Fms.Dashboard.Models;

internal sealed record DashboardDepartment(Guid Id, string Name, string ShortName);
internal sealed record DashboardMetric(Guid DepartmentId, string DepartmentName, string Metric, decimal Numerator, decimal Denominator, DateTime UpdatedAt);
internal sealed record DashboardWarning(string Id, string Kind, string Severity, string Title, string Subject, Guid DepartmentId,
    DateTime OccurredAt, string Current, string Threshold, string Description);
internal sealed record DashboardApproval(Guid Id, string Title, string Category, string SubmittedBy, Guid DepartmentId,
    DateTime SubmittedAt, decimal DurationHours, string Description);
internal sealed record DashboardFilter(int StartYear, int? Semester, Guid? DepartmentId)
{
    public string AcademicYear => $"{StartYear}-{StartYear + 1}";
    public string SemesterCode => Semester?.ToString(CultureInfo.InvariantCulture) ?? "all";
}
