namespace Fms.Accounts.Models;

/// <summary>Nobody is named when FMS loaded the data itself, at startup.</summary>
internal sealed record Delivery(Guid Id, DateTime At, string? Person, Dictionary<string, int>? Received, List<string> Problems, int ProblemCount);

/// <summary>
/// <c>MissingPeople</c> counts who still has rights although the personnel office no longer sends them.
/// <c>WaitingLecturers</c> counts who was sent and never had a role.
/// </summary>
internal sealed record DeliveryPage(List<Delivery> Items, int MissingPeople, int WaitingLecturers);
