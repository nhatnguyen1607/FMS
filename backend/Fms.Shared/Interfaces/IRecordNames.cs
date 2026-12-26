namespace Fms.Shared.Interfaces;

public interface IRecordNames
{
    IReadOnlyCollection<string> RecordTypes { get; }
    Task<IReadOnlyDictionary<Guid, RecordName>> FindAsync(string recordType, IReadOnlyCollection<Guid> ids, CancellationToken ct);
}

public sealed record RecordName(string Name, Guid OpenId);
