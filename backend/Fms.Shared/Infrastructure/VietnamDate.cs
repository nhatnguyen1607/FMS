using System.Globalization;

namespace Fms.Shared.Infrastructure;

/// <summary>The database runs in another time zone, and a day of the school is a day in Vietnam.</summary>
public static class VietnamDate
{
    public const string Zone = "'Asia/Ho_Chi_Minh'";
    public const string Today = $"(now() AT TIME ZONE {Zone})::date";

    public static async Task<DateOnly> ReadAsync(Change change)
    {
        await using var command = change.CreateCommand($"SELECT {Today}");
        return (await Sql.ReadAllAsync(command, row => row.GetFieldValue<DateOnly>(0), change.Ct)).Single();
    }

    public static int Weekday(DateOnly day) => day.DayOfWeek == DayOfWeek.Sunday ? 7 : (int)day.DayOfWeek;

    public static string PeriodRange(DateOnly day, int first, int last) =>
        $"{day.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture)}, tiết {first}–{last}";
}
