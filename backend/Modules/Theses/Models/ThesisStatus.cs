namespace Fms.Theses.Models;

internal static class ThesisStatus
{
    internal const string InProgress = "IN_PROGRESS";
    internal const string Passed = "PASSED";
    internal const string Failed = "FAILED";
    internal static readonly string[] All = [InProgress, Passed, Failed];
}

internal static class CouncilStatus
{
    internal const string Draft = "DRAFT";
    internal const string Proposed = "DEPT_PROPOSED";
    internal const string Approved = "DEAN_APPROVED";
    internal const string Rejected = "REJECTED";
    internal static readonly string[] All = [Draft, Proposed, Approved, Rejected];

    internal static bool CanBeEdited(string status) => status is Draft or Rejected;
}

internal static class CouncilRole
{
    internal const string Chair = "CHAIR";
    internal const string Secretary = "SECRETARY";
    internal const string Member = "MEMBER";
    internal static readonly string[] All = [Chair, Secretary, Member];
}

/// <summary>The four milestones, always completed in this order.</summary>
internal static class Step
{
    internal const short Outline = 1;
    internal const short Draft = 2;
    internal const short Plagiarism = 3;
    internal const short Defence = 4;
}
