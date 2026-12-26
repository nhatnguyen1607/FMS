using Fms.Shared.Interfaces;

namespace Fms.Shared.Infrastructure;

public sealed class RecordNameLookup(IEnumerable<IRecordNames> sources)
{
    private readonly Dictionary<string, IRecordNames> byType = sources
        .SelectMany(source => source.RecordTypes.Select(type => (Type: type, Source: source)))
        .ToDictionary(pair => pair.Type, pair => pair.Source, StringComparer.Ordinal);

    public bool Knows(string type) => byType.ContainsKey(type);

    /// <summary>The records of one type, or of every type, whose name contains the text.</summary>
    public async Task<List<(string Type, Guid Id)>> SearchAsync(string? type, string text, CancellationToken ct)
    {
        var found = new List<(string Type, Guid Id)>();
        foreach (var name in type is null ? byType.Keys.ToArray() : [type])
            found.AddRange((await byType[name].SearchAsync(name, text, ct)).Select(id => (name, id)));
        return found;
    }

    public async Task<IReadOnlyDictionary<(string Type, Guid Id), RecordName>> FindAsync(
        IEnumerable<(string Type, Guid Id)> records, CancellationToken ct)
    {
        var names = new Dictionary<(string Type, Guid Id), RecordName>();
        foreach (var group in records.GroupBy(record => record.Type))
        {
            if (!byType.TryGetValue(group.Key, out var source)) continue;
            var found = await source.FindAsync(group.Key, group.Select(record => record.Id).Distinct().ToArray(), ct);
            foreach (var (id, name) in found) names.Add((group.Key, id), name);
        }
        return names;
    }
}
