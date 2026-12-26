namespace Fms.Lecturers.Models;

internal sealed record HourRate(decimal? Hours, decimal? Quota, decimal? Percent, int Incomplete)
{
    internal static HourRate Sum(IEnumerable<(decimal? Hours, decimal? Quota)> values)
    {
        decimal hours = 0, quota = 0;
        var incomplete = 0;
        foreach (var value in values)
        {
            if (value is (decimal worked, decimal required))
            {
                hours += worked;
                quota += required;
            }
            else incomplete++;
        }
        return quota == 0 ? new(null, null, null, incomplete)
            : new(hours, quota, Math.Round(100 * hours / quota, 1, MidpointRounding.AwayFromZero), incomplete);
    }
}

internal sealed record DepartmentHours(Guid? Id, string? Name, int Lecturers, int Short, HourRate Teaching, HourRate Research)
{
    internal static DepartmentHours For(IEnumerable<Workload> people, bool configured, Guid? id = null, string? name = null) =>
        new(id, name, people.Count(), configured ? people.Count(person => person.State == WorkloadState.Below) : 0,
            HourRate.Sum(people.Select(person => (configured ? person.TeachingHours : null, person.TeachingQuota))),
            HourRate.Sum(people.Select(person => (configured ? person.Hours.Research : null, person.Quota.Research))));
}
