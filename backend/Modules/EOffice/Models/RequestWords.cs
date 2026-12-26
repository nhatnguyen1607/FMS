namespace Fms.EOffice.Models;

internal static class RequestKind
{
    internal const string ClassChange = "CLASS_CHANGE";
    internal const string Referral = "REFERRAL";

    /// <summary>What people ask for themselves. Only the Secretary writes a referral, for a student.</summary>
    internal static readonly string[] Own = ["LEAVE", "TRAVEL", ClassChange, "PURCHASE"];
    internal static readonly string[] All = [.. Own, Referral];
}

internal static class RequestStatus
{
    internal const string Draft = "DRAFT";
    internal const string Pending = "PENDING";
    internal const string Approved = "APPROVED";
    internal static readonly string[] All = [Draft, Pending, Approved, "REJECTED", "WITHDRAWN"];
}
