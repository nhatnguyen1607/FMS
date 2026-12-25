using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using Fms.Research.Models;
using Fms.Shared.Http;
using Microsoft.AspNetCore.Http;

namespace Fms.Research.Endpoints;

internal sealed record JoinInput(string? Role);

/// <summary>The text fields of the declaration, which arrive in one form with the evidence.</summary>
internal sealed record DeclarationInput(OutputContent Content, string Role, VersionCheck Version)
{
    private const int LongestTitle = 500;
    private const int LongestCode = 100;
    private const int LongestIssn = 50;
    private const int MostAuthors = 5000;

    /// <summary>Returns what is wrong, or null with the declaration.</summary>
    internal static string? Read(IFormCollection form, out DeclarationInput? input)
    {
        input = null;
        if (!TryReadNumber(form["academicYear"], short.MaxValue, out var year)) return "Hãy chọn năm học.";
        var category = form["category"].ToString();
        if (!Category.All.Contains(category)) return "Hãy chọn loại công trình.";
        if (WorkText.ReadTitle(form["title"]) is not { } title || !InputText.HasLength(title, 1, LongestTitle))
            return $"Tên công trình cần từ 1 đến {LongestTitle} ký tự.";
        var (doi, issn) = (WorkText.ReadCode(form["doiOrCode"]), InputText.Trim(form["issnIsbn"]));
        if (doi is not null && !InputText.HasLength(doi, 1, LongestCode)) return $"DOI hoặc mã số dài tối đa {LongestCode} ký tự.";
        if (issn is not null && !InputText.HasLength(issn, 1, LongestIssn)) return $"ISSN hoặc ISBN dài tối đa {LongestIssn} ký tự.";
        var role = form["role"].ToString();
        if (!AuthorRole.All.Contains(role)) return "Hãy chọn vai trò tác giả của bạn.";
        if (!TryReadNumber(form["totalAuthors"], MostAuthors, out var authors) || authors < 1)
            return $"Tổng số tác giả cần từ 1 đến {MostAuthors}.";
        DateTimeOffset? version = DateTimeOffset.TryParse(form["version"], CultureInfo.InvariantCulture, out var read) ? read : null;
        input = new(new((short)year, category, title, doi, issn, authors), role, new(version));
        return null;
    }

    private static bool TryReadNumber(string? text, int largest, out int number) =>
        int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out number) && number <= largest;
}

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
