using System.Text.Json;

namespace Fms.Accounts.Models;

internal sealed record AuditPerson(Guid Id, string Name, string? Email);
internal sealed record AuditItem(Guid Id, DateTime At, AuditPerson? Person, string Action, string RecordType, Guid RecordId,
    string? IpAddress, JsonElement? OldValue, JsonElement? NewValue)
{
    internal static readonly string[] HiddenValueTypes = ["lecturer_workloads", "advising_entries"];
    public bool ValuesHidden => HiddenValueTypes.Contains(RecordType);
    public string? RecordName { get; init; }
    public IReadOnlyDictionary<Guid, string> Names { get; init; } = new Dictionary<Guid, string>();
}

internal sealed record AuditPage(List<AuditItem> Items, long Total, int Page, int PageSize);
