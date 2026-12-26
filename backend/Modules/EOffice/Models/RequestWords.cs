namespace Fms.EOffice.Models;

internal static class RequestKind
{
    internal const string ClassChange = "CLASS_CHANGE";
    internal const string Referral = "REFERRAL";

    /// <summary>What people ask for themselves. Only the Secretary writes a referral, for a student.</summary>
    internal static readonly string[] Own = ["LEAVE", "TRAVEL", ClassChange, "PURCHASE"];
    internal static readonly string[] All = [.. Own, Referral];

    /// <summary>A Secretary teaches no class.</summary>
    internal static string[] For(string role) => role == "Secretary" ? ["LEAVE", "TRAVEL", "PURCHASE", Referral] : Own;

    internal static bool IsAbsence(string kind) => kind is "LEAVE" or "TRAVEL";
}

internal static class RequestStatus
{
    internal const string Draft = "DRAFT";
    internal const string Pending = "PENDING";
    internal const string Approved = "APPROVED";
    internal const string Cancelled = "CANCELLED";
    internal static readonly string[] All = [Draft, Pending, Approved, "REJECTED", "WITHDRAWN", Cancelled];
}
