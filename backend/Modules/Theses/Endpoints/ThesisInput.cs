using System.Diagnostics.CodeAnalysis;
using Fms.Shared.Http;
using Fms.Theses.Data;
using Fms.Theses.Models;

namespace Fms.Theses.Endpoints;

internal sealed record ReasonInput(string? Reason, DateTimeOffset? Version)
{
    private const int ShortestReason = 2;
    private const int LongestReason = 500;

    internal static readonly string Problem = $"Lý do cần từ {ShortestReason} đến {LongestReason} ký tự.";

    internal bool TryRead([NotNullWhen(true)] out string? reason)
    {
        reason = InputText.Trim(Reason);
        return InputText.HasLength(reason, ShortestReason, LongestReason);
    }
}

internal sealed record VersionInput(DateTimeOffset? Version);

internal static class DeadlineInput
{
    internal const string Problem = "Hãy nhập đủ hạn của bốn mốc, mốc sau không sớm hơn mốc trước.";

    internal static bool IsValid([NotNullWhen(true)] DateOnly[]? dates) =>
        dates is { Length: Step.Defence } && dates.Zip(dates.Skip(1)).All(pair => pair.First <= pair.Second);
}

internal sealed record DeadlinesInput(Guid? SemesterId, DateOnly[]? Dates);

/// <summary>The dates are only needed for the first thesis of a faculty in a semester.</summary>
internal sealed record RegistrationInput(Guid? StudentId, Guid? SemesterId, Guid? DepartmentId, Guid? SupervisorId, string? TitleVi,
    string? TitleEn, DateOnly[]? Deadlines)
{
    internal string? Read(out RegistrationContent? content)
    {
        content = null;
        if (StudentId is not { } student || SemesterId is not { } semester || DepartmentId is not { } department)
            return "Hãy chọn sinh viên, học kỳ và Bộ môn.";
        if (new TopicInput(TitleVi, TitleEn, SupervisorId, null).Read(out var topic) is { } problem) return problem;
        if (Deadlines is not null && !DeadlineInput.IsValid(Deadlines)) return DeadlineInput.Problem;
        content = new(student, semester, department, topic!, Deadlines);
        return null;
    }
}

internal sealed record TopicInput(string? TitleVi, string? TitleEn, Guid? SupervisorId, DateTimeOffset? Version)
{
    private const int LongestTitle = 300;

    /// <summary>Returns what is wrong, or null with the content.</summary>
    internal string? Read(out TopicContent? topic)
    {
        topic = null;
        var (vietnamese, english) = (InputText.Trim(TitleVi), InputText.Trim(TitleEn));
        if (!InputText.HasLength(vietnamese, 1, LongestTitle) || !InputText.HasLength(english, 1, LongestTitle))
            return $"Tên đề tài tiếng Việt và tiếng Anh cần từ 1 đến {LongestTitle} ký tự.";
        if (SupervisorId is not { } supervisor) return "Hãy chọn giảng viên hướng dẫn.";
        topic = new(vietnamese, english, supervisor);
        return null;
    }
}

internal sealed record ReviewerInput(Guid? ReviewerId, DateTimeOffset? Version);

internal sealed record PlagiarismInput(decimal? Rate, DateTimeOffset? Version)
{
    internal bool TryRead(out decimal rate)
    {
        rate = Rate ?? -1;
        return Decimals.IsBetween(rate, 100);
    }
}

internal sealed record ScoresInput(decimal? Supervisor, decimal? Reviewer, decimal? Council, DateTimeOffset? Version)
{
    internal bool TryRead([NotNullWhen(true)] out ScoreContent? scores)
    {
        scores = this is { Supervisor: { } supervisor, Reviewer: { } reviewer, Council: { } council } ? new(supervisor, reviewer, council) : null;
        return scores is not null && new[] { scores.Supervisor, scores.Reviewer, scores.Council }.All(score => Decimals.IsBetween(score, 10));
    }
}

internal static class Decimals
{
    /// <summary>The database would round a third decimal without a word.</summary>
    internal static bool IsBetween(decimal value, decimal largest) => value >= 0 && value <= largest && decimal.Round(value, 2) == value;
}

internal sealed record MemberInput(Guid? LecturerId, string? Role);

internal sealed record CouncilInput(Guid? SemesterId, string? Name, DateTimeOffset? DefendsAt, string? Room, MemberInput[]? Members,
    Guid[]? ThesisIds, DateTimeOffset? Version)
{
    private const int LongestRoom = 50;

    /// <summary>Returns what is wrong, or null with the content.</summary>
    internal string? Read(out CouncilContent? content)
    {
        content = null;
        var (name, room) = (InputText.Trim(Name), InputText.Trim(Room));
        if (!InputText.HasLength(name, 2, 150)) return "Tên hội đồng cần từ 2 đến 150 ký tự.";
        if (room is not null && !InputText.HasLength(room, 1, LongestRoom)) return $"Tên phòng dài tối đa {LongestRoom} ký tự.";
        var members = new List<MemberContent>();
        foreach (var member in Members ?? [])
        {
            if (member is not { LecturerId: { } lecturer, Role: { } role } || !CouncilRole.All.Contains(role))
                return "Hãy chọn giảng viên và vai trò cho từng thành viên.";
            members.Add(new(lecturer, role));
        }
        if (members.DistinctBy(member => member.LecturerId).Count() != members.Count) return "Mỗi giảng viên chỉ có một vai trò trong hội đồng.";
        if (members.Count(member => member.Role == CouncilRole.Chair) > 1 || members.Count(member => member.Role == CouncilRole.Secretary) > 1)
            return "Hội đồng chỉ có một chủ tịch và một thư ký.";
        content = new(name, DefendsAt, room, [.. members], [.. (ThesisIds ?? []).Distinct()]);
        return null;
    }
}
