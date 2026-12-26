using System.Text;
using System.Text.RegularExpressions;
using Fms.Shared.Http;

namespace Fms.Research.Models;

/// <summary>Writes the same work in the same way, so that a copied link, an extra space or an accent typed apart from its letter does not hide a duplicate.</summary>
internal static partial class WorkText
{
    internal static string? ReadTitle(string? text) => InputText.Trim(text) is { } title ? Spaces().Replace(title, " ").Normalize(NormalizationForm.FormC) : null;

    internal static string? ReadCode(string? text) => InputText.Trim(DoiPrefix().Replace(InputText.Trim(text) ?? "", ""));

    [GeneratedRegex(@"\s+")]
    private static partial Regex Spaces();

    [GeneratedRegex(@"^(https?://(dx\.)?doi\.org/|doi:\s*)", RegexOptions.IgnoreCase)]
    private static partial Regex DoiPrefix();
}
