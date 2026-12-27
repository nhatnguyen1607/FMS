using System.Text.Json;
using Fms.Accounts.Models;
using Fms.Shared.Infrastructure;

namespace Fms.Accounts.Data;

internal sealed class AuditNames(RecordNameLookup lookup)
{
    private static readonly string[] ValueTypes =
        ["users", "faculties", "departments", "semesters", "majors", "courses", "students", "student_classes", "program_outcomes",
            "theses", "files", "requests", "research_outputs", "student_projects", "conferences", "syllabuses", "lab_rooms", "advising_entries"];

    internal async Task<List<AuditItem>> ResolveAsync(List<AuditItem> rows, CancellationToken ct)
    {
        var idsByRow = rows.Select(FindIds).ToArray();
        var valueIds = idsByRow.SelectMany(ids => ids).Distinct().ToArray();
        var records = rows.Select(row => (row.RecordType, row.RecordId));
        var names = await lookup.FindAsync(records.Concat(valueIds.SelectMany(id => ValueTypes.Select(type => (type, id)))), ct);
        var valueNames = new Dictionary<Guid, string>();
        foreach (var type in ValueTypes)
            foreach (var id in valueIds)
                if (names.TryGetValue((type, id), out var name)) valueNames.TryAdd(id, name.Name);

        return [.. rows.Select((row, index) => row with
        {
            RecordName = names.GetValueOrDefault((row.RecordType, row.RecordId))?.Name,
            Names = idsByRow[index].Where(valueNames.ContainsKey).ToDictionary(id => id, id => valueNames[id]),
        })];
    }

    private static HashSet<Guid> FindIds(AuditItem row)
    {
        var ids = new HashSet<Guid>();
        if (row.RecordType == "files") return ids;
        Visit(row.OldValue.GetValueOrDefault(), ids);
        Visit(row.NewValue.GetValueOrDefault(), ids);
        return ids;
    }

    private static void Visit(JsonElement value, HashSet<Guid> ids)
    {
        switch (value.ValueKind)
        {
            case JsonValueKind.String:
                if (Guid.TryParse(value.GetString(), out var id)) ids.Add(id);
                break;
            case JsonValueKind.Array:
                foreach (var child in value.EnumerateArray()) Visit(child, ids);
                break;
            case JsonValueKind.Object:
                foreach (var property in value.EnumerateObject())
                {
                    if (Guid.TryParse(property.Name, out var key)) ids.Add(key);
                    Visit(property.Value, ids);
                }
                break;
        }
    }
}
