namespace Fms.Theses.Models;

/// <summary>The approved weights in percent, which add up to 100, and the mark to pass.</summary>
internal sealed record GradeStandard(decimal SupervisorWeight, decimal ReviewerWeight, decimal CouncilWeight, decimal PassMark)
{
    /// <summary>The rounded score decides, so the result always agrees with the score on the screen.</summary>
    internal (decimal Final, string Status) Grade(decimal supervisor, decimal reviewer, decimal council)
    {
        var final = Math.Round((supervisor * SupervisorWeight + reviewer * ReviewerWeight + council * CouncilWeight) / 100, 2,
            MidpointRounding.AwayFromZero);
        return (final, final >= PassMark ? ThesisStatus.Passed : ThesisStatus.Failed);
    }
}
