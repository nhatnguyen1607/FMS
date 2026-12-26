namespace Fms.Shared.Infrastructure;

/// <summary>The database runs in another time zone, and a day of the school is a day in Vietnam.</summary>
public static class VietnamDate
{
    public const string Today = "(now() AT TIME ZONE 'Asia/Ho_Chi_Minh')::date";
}
