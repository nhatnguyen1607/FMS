using System.Text.Json;

namespace Fms.Accounts.Models;

internal sealed record AuditPerson(Guid Id, string Name, string? Email);
internal sealed record AuditItem(Guid Id, DateTime At, AuditPerson? Person, string Action, string RecordType, Guid RecordId,
    string? IpAddress, JsonElement? OldValue, JsonElement? NewValue)
{
    /// <summary>What an Admin manages. Of everything else the history only tells who did what, so a new type stays closed.</summary>
    internal static readonly string[] ShownValueTypes =
        ["users", "assignments", "faculties", "departments", "semesters", "majors", "courses", "programs", "student_classes",
            "lab_rooms", "lab_equipment", "school_data", "report_exports", "files", "sign_ins"];
    public bool ValuesHidden => !ShownValueTypes.Contains(RecordType);
    public string? RecordName { get; init; }
    public IReadOnlyDictionary<Guid, string> Names { get; init; } = new Dictionary<Guid, string>();
}

internal sealed record AuditPage(List<AuditItem> Items, long Total, int Page, int PageSize);
