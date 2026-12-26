namespace Fms.Labs.Models;

internal sealed record Named(Guid Id, string Name);
internal sealed record Coded(Guid Id, string Code, string Name);
internal sealed record RoomInput(Guid FacultyId, string? Code, string? Name, int Capacity, bool InUse, DateTimeOffset? Version);
internal sealed record EquipmentInput(string? Code, string? Name, int Quantity, string? Condition, DateTimeOffset? Version);
internal sealed record BookingInput(Guid RoomId, DateOnly UsedOn, short FirstPeriod, short LastPeriod, string? Purpose, int PeopleCount,
    DateTimeOffset? Version);
internal sealed record ReportInput(Guid EquipmentId, string? Description);
internal sealed record HandlingInput(string? Condition, string? Outcome, DateTimeOffset? Version);
internal sealed record RoomItem(Guid Id, string Code, string Name, int Capacity, bool InUse, Named Faculty,
    long EquipmentCount, long BrokenCount, long OpenReports);
internal sealed record EquipmentItem(Guid Id, string Code, string Name, int Quantity, string Condition, long OpenReports, DateTimeOffset Version);
internal sealed record BookingItem(Guid Id, Coded Room, DateOnly UsedOn, int FirstPeriod, int LastPeriod, Named BookedBy, Named? Department,
    string Purpose, int PeopleCount, string Status, DateTimeOffset CreatedAt, bool MayDecide);
internal sealed record BookingDetail(BookingItem Item, Named Faculty, int Capacity, string? ReviewedBy,
    DateTimeOffset? ReviewedAt, string? ReviewNote, DateTimeOffset Version);
internal sealed record ScheduleEntry(DateOnly Day, int FirstPeriod, int LastPeriod, string Kind, string? Title);
