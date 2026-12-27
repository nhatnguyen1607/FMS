using System.Diagnostics.CodeAnalysis;
using Fms.Shared.Http;
using Fms.Teaching.Models;

namespace Fms.Teaching.Endpoints;

internal sealed record OpenInput(Guid? SemesterId);

internal sealed record VersionInput(DateTimeOffset? Version);

internal sealed record ReplacementInput(Guid? LecturerId, string? Reason, DateTimeOffset? Version);

internal sealed record ReasonInput(string? Reason, DateTimeOffset? Version = null)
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
internal sealed record AssignmentInput(Guid? LecturerId, string? OverloadReason, DateTimeOffset? Version)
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
