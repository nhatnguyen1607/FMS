using System.Diagnostics.CodeAnalysis;
using Fms.Lecturers.Models;
using Fms.Shared.Http;

namespace Fms.Lecturers.Endpoints;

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
