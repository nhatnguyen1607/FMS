namespace Fms.Shared.Infrastructure;

/// <summary>The database runs in another time zone, and a day of the school is a day in Vietnam.</summary>
public static class VietnamDate
{
    public const string Zone = "'Asia/Ho_Chi_Minh'";
    public const string Today = $"(now() AT TIME ZONE {Zone})::date";
}
