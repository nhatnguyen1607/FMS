namespace Fms.Faculties.Endpoints;

internal static class NameInput
{
    /// <summary>Returns the trimmed name, or null when the database would refuse it.</summary>
    internal static string? Read(string? input)
    {
        var name = input?.Trim();
        return name is not null && !name.Contains('\0') && name.EnumerateRunes().Count() is >= 2 and <= 150 ? name : null;
    }
}
