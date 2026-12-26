using System.Text.Json.Serialization;
using Fms.Lecturers.Interfaces;

namespace Fms.Lecturers.Models;

internal sealed record WorkloadPerson(Guid Id, string Name, string? StaffCode, Guid? DepartmentId, string? Department);

/// <summary>What the personnel office sent. A null was not sent.</summary>
internal sealed record Quota(decimal? Teaching, decimal? Research, decimal? Reduction)
{
    internal bool IsComplete => Teaching is not null && Research is not null && Reduction is not null;
}

internal sealed record Hours(decimal? Teaching, decimal? Thesis, decimal? Research);

internal sealed record Closing(DateTimeOffset At, string By);

/// <summary>
/// The yearly hours of one lecturer. Teaching and theses together are compared with the teaching quota after its reduction.
/// Research has its own quota and never makes up for teaching. A null is a number that is not known, never a zero.
/// </summary>
internal sealed record Workload(WorkloadPerson Person, Quota Quota, Hours Hours, IReadOnlyList<string> MissingForTeaching,
    IReadOnlyList<string> MissingForResearch, Closing? Closing)
{
    internal decimal? TeachingHours => Hours.Teaching + Hours.Thesis;
    internal decimal? TeachingQuota => Quota.Teaching - Quota.Reduction;
    internal bool Overloaded => TeachingLimit.Exceeded(TeachingHours, TeachingQuota);
    internal decimal? Share => TeachingQuota == 0 ? decimal.MaxValue : TeachingHours / TeachingQuota;
    private decimal? Balance => TeachingHours - TeachingQuota;

    internal decimal? Overtime => Balance is { } balance ? Math.Max(0, balance) : null;
    internal decimal? MissingHours => Balance is { } balance ? Math.Max(0, -balance) : null;
    internal string State => WorkloadState.Of(IsComplete, MissingHours);
    internal bool IsComplete => Quota.IsComplete && Balance is not null && Hours.Research is not null;

    internal static Workload Calculate(WorkloadPerson person, Quota quota, ILookup<WorkloadPart, WorkloadItem> items)
    {
        string[] quotaMissing = quota.IsComplete ? [] : [RuleCodes.Quota];
        return new(person, quota, new(Sum(WorkloadPart.Teaching), Sum(WorkloadPart.Thesis), Sum(WorkloadPart.Research)),
            [.. quotaMissing.Concat(Missing(WorkloadPart.Teaching)).Concat(Missing(WorkloadPart.Thesis)).Distinct()],
            [.. quotaMissing.Concat(Missing(WorkloadPart.Research)).Distinct()], null);

        decimal? Sum(WorkloadPart part) => items[part].Any(item => item.Hours is null) ? null : items[part].Sum(item => item.Hours!.Value);
        IEnumerable<string> Missing(WorkloadPart part) => items[part].SelectMany(item => item.Missing);
    }
}

internal static class WorkloadState
{
    internal const string Incomplete = "INCOMPLETE";
    internal const string Below = "BELOW";
    internal const string Met = "MET";
    internal static readonly string[] All = [Incomplete, Below, Met];

    internal static string Of(bool isComplete, decimal? missingHours) =>
        !isComplete || missingHours is null ? Incomplete : missingHours > 0 ? Below : Met;
}

internal sealed record WorkloadNumbers(decimal? TeachingQuota, decimal? ReductionHours, decimal? ResearchQuota, decimal? TeachingHours,
    decimal? ThesisHours, decimal? ResearchHours, decimal? OvertimeHours)
{
    internal static WorkloadNumbers From(Workload workload) => new(workload.Quota.Teaching, workload.Quota.Reduction, workload.Quota.Research,
        workload.Hours.Teaching, workload.Hours.Thesis, workload.Hours.Research, workload.Overtime);
}

/// <summary>Without numbers when the viewer may only see missing hours.</summary>
internal sealed record WorkloadRow(WorkloadPerson Person, string State, decimal? MissingHours, IReadOnlyList<string> Missing,
    WorkloadNumbers? Numbers)
{
    internal static WorkloadRow For(Workload workload, WorkloadScope scope) => scope.SeesNumbers
        ? new(workload.Person, workload.State, workload.MissingHours,
            [.. workload.MissingForTeaching.Union(workload.MissingForResearch)], WorkloadNumbers.From(workload))
        : new(workload.Person, WorkloadState.Of(true, workload.MissingHours), workload.MissingHours,
            workload.MissingHours is null ? workload.MissingForTeaching : [], null);
}

internal sealed record WorkloadCounts(int Incomplete, int Below, int Met, int? Overloaded, decimal MissingHours);

/// <summary>The problems say why the year cannot be closed yet.</summary>
internal sealed record YearState(DateTimeOffset? ClosedAt, string? ClosedBy, IReadOnlyList<string> Problems);

/// <summary>Only the Dean closes a year, so others get no year state.</summary>
internal sealed record WorkloadPage(List<WorkloadRow> Items, int Total, int Page, int PageSize, WorkloadCounts Counts, YearState? Year,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    DepartmentHours[]? Departments,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    DepartmentHours? Faculty);

internal sealed record OwnItem(string Part, Guid RecordId, string Title, string Detail, decimal? Hours, IReadOnlyList<string> Missing);

internal sealed record OwnWorkload(short AcademicYear, string State, decimal? MissingHours, IReadOnlyList<string> Missing,
    WorkloadNumbers Numbers, DateTimeOffset? ClosedAt, List<OwnItem> Items);
