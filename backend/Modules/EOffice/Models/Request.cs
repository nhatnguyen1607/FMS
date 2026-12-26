using Fms.Shared.Http;

namespace Fms.EOffice.Models;

internal sealed record NamedId(Guid Id, string Name);
internal sealed record Student(Guid Id, string Code, string Name);
internal sealed record CurrentStep(int StepNo, string Role, DateTime ReceivedAt, bool Overdue, bool MayDecide);
internal sealed record RequestStep(int StepNo, string Role, DateTime? ReceivedAt, DateTime? DecidedAt, string? DecidedBy,
    bool ByDelegation, bool InPlace, string? Result, string? Reason, bool Overdue);
internal sealed record RequestActions(bool CanEdit, bool CanSubmit, bool CanWithdraw, bool CanDecide, bool CanCopy, bool CanCancel,
    bool CanSettleCancel);
internal sealed record RequestItem(Guid Id, string Code, string Kind, string Status, string Title, NamedId Author, NamedId Faculty,
    NamedId? Department, DateOnly? StartsOn, DateOnly? EndsOn, long? Amount, string? StudentName, DateTime CreatedAt, CurrentStep? Current, DateTime? CancelRequestedAt);
internal sealed record RequestFacts(Guid Id, string Kind, string Status, Guid Author, Guid Faculty, Guid? Department,
    bool HasDecision, CurrentStep? Current, bool CancelRequested = false, bool IsOver = false);
internal sealed record RequestRecord(RequestItem Item, RequestFacts Facts, DateTimeOffset Version, RequestContent Content, Student? Student, Guid? FileId, string? FileName,
    string? CancelReason);
internal sealed record RequestContent(string Title, string Content, DateOnly? StartsOn, DateOnly? EndsOn, long? Amount, Guid? StudentId);
internal sealed record ClassChange(Guid SemesterId, string SemesterCode, string ClassCode, DateOnly OldDate, short OldFirstPeriod,
    short OldLastPeriod, DateOnly NewDate, short NewFirstPeriod, short NewLastPeriod, string NewRoom);

/// <summary>What the new time of a class change meets. Certain clashes refuse the request, waiting ones only warn.</summary>
internal sealed record ClashReport(IReadOnlyList<string> Certain, IReadOnlyList<string> Waiting)
{
    internal static readonly ClashReport None = new([], []);
    internal Refusal? Refusal => Certain.Count == 0 ? null : new(409, string.Join(' ', Certain));
}

internal sealed record Semester(string Code, DateOnly StartsOn, DateOnly EndsOn)
{
    internal bool Includes(DateOnly day) => day >= StartsOn && day <= EndsOn;
}
internal sealed record DelegationDates(DateOnly StartsOn, DateOnly EndsOn);
