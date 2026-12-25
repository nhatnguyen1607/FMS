namespace Fms.Teaching.Models;

internal static class PlanStatus
{
    internal const string Draft = "DRAFT";
    internal const string Proposed = "DEPT_PROPOSED";
    internal const string Approved = "DEAN_APPROVED";
    internal const string Rejected = "REJECTED";
    internal const string Synced = "SYNCED_SIS";

    internal static readonly string[] All = [Draft, Proposed, Approved, Rejected, Synced];

    internal static bool CanBeEdited(string status) => status is Draft or Rejected;
}
