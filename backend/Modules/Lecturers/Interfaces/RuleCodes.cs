namespace Fms.Lecturers.Interfaces;

/// <summary>The names of the numbers that a faculty decides for an academic year.</summary>
public static class RuleCodes
{
    public const string HoursPerCredit = "HOURS_PER_CREDIT";
    public const string ClassSize = "K_SIZE";
    public const string LanguagePrefix = "K_LANG_";
    public const string ThesisHours = "THESIS_HOURS";
    public const string IndexedPaperTarget = "INDEXED_PAPER_TARGET";
    public const string SupervisedTheses = "SUPERVISED_THESES";
    public const string SupervisorWeight = "THESIS_WEIGHT_SUPERVISOR";
    public const string ReviewerWeight = "THESIS_WEIGHT_REVIEWER";
    public const string CouncilWeight = "THESIS_WEIGHT_COUNCIL";
    public const string PassMark = "PASS_MARK";
    public const string ResearchHoursPrefix = "RESEARCH_HOURS_";
    public const string LeadAuthorShare = "LEAD_AUTHOR_SHARE";

    /// <summary>Not decided by the faculty: the personnel office sends the quota of each lecturer.</summary>
    public const string Quota = "QUOTA";
}
