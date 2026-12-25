using System.Diagnostics.CodeAnalysis;
using Fms.Shared.Http;
using Fms.Teaching.Models;

namespace Fms.Teaching.Endpoints;

internal sealed record OpenInput(Guid? SemesterId);

internal sealed record ReasonInput(string? Reason)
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

/// <summary>No lecturer means that the section loses its lecturer. The reason explains more than 150% of the quota.</summary>
internal sealed record AssignmentInput(Guid? LecturerId, string? OverloadReason)
{
    internal bool TryRead(out AssignmentContent? content)
    {
        content = null;
        if (LecturerId is not { } lecturer) return true;
        string? reason = null;
        if (InputText.Trim(OverloadReason) is not null && !new ReasonInput(OverloadReason).TryRead(out reason)) return false;
        content = new(lecturer, reason);
        return true;
    }
}

internal sealed record SessionInput(int? Weekday, int? FirstPeriod, int? LastPeriod, string? Room)
{
    // A typing check, not a rule of the school.
    private const int LastPossiblePeriod = 20;

    internal bool TryRead([NotNullWhen(true)] out Session? session)
    {
        var room = InputText.Trim(Room);
        session = Weekday is >= 1 and <= 7 && FirstPeriod is >= 1 && LastPeriod is <= LastPossiblePeriod && FirstPeriod <= LastPeriod &&
            InputText.HasLength(room, 1, 50)
            ? new((short)Weekday, (short)FirstPeriod, (short)LastPeriod, room)
            : null;
        return session is not null;
    }
}

internal sealed record SectionInput(Guid? CourseId, string? ClassCode, int? StudentCount, string? Language, string? ClassType,
    SessionInput?[]? Sessions)
{
    private const int MostStudents = 1000;
    private const int MostSessions = 14;

    internal bool TryRead([NotNullWhen(true)] out SectionContent? content, [NotNullWhen(false)] out string? error)
    {
        content = null;
        error = null;
        var code = InputText.Trim(ClassCode);
        var sessions = new List<Session>();
        if (CourseId is not { } course) error = "Hãy chọn học phần.";
        else if (!InputText.HasLength(code, 1, 30)) error = "Mã lớp cần từ 1 đến 30 ký tự.";
        else if (StudentCount is not (>= 0 and <= MostStudents)) error = $"Sĩ số phải từ 0 đến {MostStudents}.";
        else if (Language is not ("VI" or "EN")) error = "Hãy chọn ngôn ngữ giảng dạy.";
        else if (ClassType is not ("STANDARD" or "CLC")) error = "Hãy chọn loại lớp.";
        else if (!TryReadSessions(sessions)) error = "Mỗi buổi học cần có thứ, tiết bắt đầu, tiết kết thúc và phòng.";
        else if (HasOverlap(sessions)) error = "Các buổi học của lớp không được trùng nhau.";
        else content = new(course, code, StudentCount.Value, Language, ClassType, sessions);
        return content is not null;
    }

    private bool TryReadSessions(List<Session> sessions)
    {
        if (Sessions is not { Length: >= 1 and <= MostSessions }) return false;
        foreach (var input in Sessions)
        {
            if (input is null || !input.TryRead(out var session)) return false;
            sessions.Add(session);
        }
        sessions.Sort((left, right) => (left.Weekday, left.FirstPeriod).CompareTo((right.Weekday, right.FirstPeriod)));
        return true;
    }

    private static bool HasOverlap(List<Session> sorted) =>
        sorted.Zip(sorted.Skip(1)).Any(pair => pair.First.Weekday == pair.Second.Weekday && pair.Second.FirstPeriod <= pair.First.LastPeriod);
}
