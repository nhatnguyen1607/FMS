using System.Diagnostics.CodeAnalysis;
using Fms.Catalog.Models;
using Fms.Shared.Http;

namespace Fms.Catalog.Endpoints;

/// <summary>The department is only read when a course is added. A course never moves to another department.</summary>
internal sealed record CourseInput(Guid? DepartmentId, Guid? MajorId, string? Code, string? Name, int? Credits)
{
    private const int LargestCredits = 99;

    internal bool TryRead([NotNullWhen(true)] out CourseContent? content, [NotNullWhen(false)] out string? error)
    {
        content = null;
        error = null;
        var code = InputText.Trim(Code);
        var name = InputText.Trim(Name);
        if (!InputText.HasLength(code, 1, 20)) error = "Mã học phần cần từ 1 đến 20 ký tự.";
        else if (!InputText.HasLength(name, 2, 200)) error = "Tên học phần cần từ 2 đến 200 ký tự.";
        else if (Credits is not (>= 1 and <= LargestCredits)) error = $"Số tín chỉ phải từ 1 đến {LargestCredits}.";
        else content = new(code, name, (short)Credits, MajorId);
        return content is not null;
    }
}
