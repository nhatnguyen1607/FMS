using System.Diagnostics.CodeAnalysis;

namespace Fms.Shared.Http;

public sealed record ReasonInput(string? Reason, DateTimeOffset? Version)
{
    private const int ShortestReason = 2;
    private const int LongestReason = 500;

    public static readonly string Problem = $"Lý do cần từ {ShortestReason} đến {LongestReason} ký tự.";

    public bool TryRead([NotNullWhen(true)] out string? reason)
    {
        reason = InputText.Trim(Reason);
        return InputText.HasLength(reason, ShortestReason, LongestReason);
    }
}

public sealed record VersionInput(DateTimeOffset? Version);
