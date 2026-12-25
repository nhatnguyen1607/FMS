using System.Diagnostics.CodeAnalysis;

namespace Fms.Shared.Http;

public static class InputText
{
    /// <summary>Returns null when nothing is left after trimming.</summary>
    public static string? Trim(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    /// <summary>Counts characters like PostgreSQL does, and refuses the one character it cannot store.</summary>
    public static bool HasLength([NotNullWhen(true)] string? value, int shortest, int longest) =>
        value is not null && !value.Contains('\0') && value.EnumerateRunes().Count() is var length &&
        length >= shortest && length <= longest;
}
