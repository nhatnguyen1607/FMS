namespace Fms.Shared.Interfaces;

/// <summary>Takes in the data of the school offices again while FMS runs.</summary>
public interface ISchoolDataReceiver
{
    /// <summary>Returns null when another load is still running.</summary>
    Task<SchoolDataOutcome?> TryReceiveAsync(Actor actor);
}

/// <summary>Either the number of rows of every kind, or the mistakes because of which nothing was saved. Neither when nothing was sent.</summary>
public sealed record SchoolDataOutcome(IReadOnlyDictionary<string, int>? Received, IReadOnlyList<string> Problems)
{
    public static readonly SchoolDataOutcome Nothing = new(null, []);
}
