namespace Fms.Shared.Interfaces;

/// <summary>
/// A module whose records end by the calendar alone writes those entries here. It runs before the history is read, so no timer is needed.
/// </summary>
public interface ILateHistory
{
    /// <summary>Writes each entry once, however often it runs.</summary>
    Task RecordAsync(CancellationToken ct);
}
