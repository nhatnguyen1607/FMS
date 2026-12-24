using System.Diagnostics.CodeAnalysis;
using Fms.Lecturers.Models;

namespace Fms.Lecturers.Endpoints;

internal sealed record TitlesInput(string? AcademicRank, string? Degree)
{
    internal bool TryRead([NotNullWhen(true)] out Titles? titles, [NotNullWhen(false)] out string? error)
    {
        titles = null;
        error = this switch
        {
            { AcademicRank: { } rank } when !Titles.IsAcademicRank(rank) => "Học hàm không hợp lệ.",
            { Degree: { } degree } when !Titles.IsDegree(degree) => "Học vị không hợp lệ.",
            _ => null,
        };
        if (error is not null) return false;
        titles = new(AcademicRank, Degree);
        return true;
    }
}

internal sealed record ResearchInput(string? ResearchInterests)
{
    /// <summary>The text is null when nothing was filled in.</summary>
    internal bool TryRead(out string? text, [NotNullWhen(false)] out string? error)
    {
        text = InputText.Trim(ResearchInterests);
        error = text is null || InputText.HasLength(text, 1, 2000) ? null : "Hướng nghiên cứu tối đa 2000 ký tự.";
        return error is null;
    }
}

internal sealed record QualificationInput(string? Kind, string? Title, string? FieldOfStudy, string? Issuer, int? IssuedYear)
{
    private const int EarliestYear = 1950;
    private static readonly TimeSpan VietnamOffset = TimeSpan.FromHours(7);

    internal bool TryRead([NotNullWhen(true)] out QualificationContent? content, [NotNullWhen(false)] out string? error)
    {
        content = null;
        var title = InputText.Trim(Title);
        var field = InputText.Trim(FieldOfStudy);
        var issuer = InputText.Trim(Issuer);
        var currentYear = DateTimeOffset.UtcNow.ToOffset(VietnamOffset).Year;

        error = null;
        if (Kind is not ("EDUCATION" or "LANGUAGE" or "PEDAGOGY")) error = "Loại văn bằng, chứng chỉ không hợp lệ.";
        else if (!InputText.HasLength(title, 2, 200)) error = "Tên văn bằng, chứng chỉ cần từ 2 đến 200 ký tự.";
        else if (field is not null && Kind != "EDUCATION") error = "Ngành đào tạo chỉ dùng cho văn bằng đào tạo.";
        else if (field is not null && !InputText.HasLength(field, 1, 200)) error = "Ngành đào tạo tối đa 200 ký tự.";
        else if (!InputText.HasLength(issuer, 2, 200)) error = "Nơi cấp cần từ 2 đến 200 ký tự.";
        else if (IssuedYear is not { } year || year < EarliestYear || year > currentYear)
            error = $"Năm cấp phải từ {EarliestYear} đến {currentYear}.";
        else content = new(Kind, title, field, issuer, (short)year);
        return content is not null;
    }
}

internal static class InputText
{
    /// <summary>Returns null when nothing is left after trimming.</summary>
    internal static string? Trim(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    /// <summary>Counts characters like PostgreSQL does, and refuses the one character it cannot store.</summary>
    internal static bool HasLength([NotNullWhen(true)] string? value, int shortest, int longest) =>
        value is not null && !value.Contains('\0') && value.EnumerateRunes().Count() is var length &&
        length >= shortest && length <= longest;
}
