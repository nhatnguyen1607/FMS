namespace Fms.EOffice.Models;

internal sealed record ProposedClassChange(Guid SemesterId, string? ClassCode, DateOnly? OldDate, short? OldFirstPeriod,
    DateOnly? NewDate, short? NewFirstPeriod, short? NewLastPeriod, string? NewRoom)
{
    internal static ProposedClassChange From(ClassChange move) => new(move.SemesterId, move.ClassCode, move.OldDate, move.OldFirstPeriod,
        move.NewDate, move.NewFirstPeriod, move.NewLastPeriod, move.NewRoom);
}
