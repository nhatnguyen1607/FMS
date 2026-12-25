using System.Globalization;
using System.Text.Json;
using Fms.Shared.Http;
using Fms.Syllabuses.Models;
using Microsoft.AspNetCore.Http;

namespace Fms.Syllabuses.Endpoints;

/// <summary>The fields of a version, which arrive in one form with the PDF. The outcomes are JSON inside that form.</summary>
internal sealed record SyllabusInput(SyllabusContent Content, VersionCheck Version)
{
    private const int LongestNote = 1000;
    private const int LongestCode = 20;
    private const int LongestContent = 1000;
    private const int MostOutcomes = 50;
    private const string Unreadable = "Không đọc được danh sách CLO. Hãy tải lại trang rồi thử lại.";

    private sealed record OutcomeInput(string? Code, string? Content, Guid[]? Links);

    /// <summary>Returns what is wrong, or null with the input.</summary>
    internal static string? Read(IFormCollection form, out SyllabusInput? input)
    {
        input = null;
        var note = InputText.Trim(form["changeNote"]);
        if (note is not null && !InputText.HasLength(note, 1, LongestNote)) return $"Nội dung thay đổi dài tối đa {LongestNote} ký tự.";
        if (ReadOutcomes(form["outcomes"], out var outcomes) is { } problem) return problem;
        DateTimeOffset? version = DateTimeOffset.TryParse(form["version"], CultureInfo.InvariantCulture, out var read) ? read : null;
        input = new(new(note, outcomes), new(version));
        return null;
    }

    private static string? ReadOutcomes(string? text, out IReadOnlyList<CourseOutcome> outcomes)
    {
        outcomes = [];
        OutcomeInput?[]? sent;
        try
        {
            sent = JsonSerializer.Deserialize<OutcomeInput?[]>(text ?? "", JsonSerializerOptions.Web);
        }
        catch (JsonException)
        {
            return Unreadable;
        }
        if (sent is null || sent.Contains(null)) return Unreadable;
        if (sent.Length > MostOutcomes) return $"Một đề cương có tối đa {MostOutcomes} CLO.";
        var read = sent.Select(outcome => new CourseOutcome(InputText.Trim(outcome!.Code) ?? "", InputText.Trim(outcome.Content) ?? "", outcome.Links ?? [])).ToList();
        if (!read.All(outcome => InputText.HasLength(outcome.Code, 1, LongestCode))) return $"Mã CLO cần từ 1 đến {LongestCode} ký tự.";
        if (!read.All(outcome => InputText.HasLength(outcome.Content, 1, LongestContent))) return $"Nội dung CLO cần từ 1 đến {LongestContent} ký tự.";
        if (read.DistinctBy(outcome => outcome.Code.ToLowerInvariant()).Count() < read.Count) return "Mỗi mã CLO chỉ được dùng một lần.";
        outcomes = read;
        return null;
    }
}
