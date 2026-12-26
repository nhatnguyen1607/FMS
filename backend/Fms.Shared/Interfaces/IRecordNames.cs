namespace Fms.Shared.Interfaces;

public interface IRecordNames
{
    IReadOnlyCollection<string> RecordTypes { get; }
    Task<IReadOnlyDictionary<Guid, RecordName>> FindAsync(string recordType, IReadOnlyCollection<Guid> ids, CancellationToken ct);

    /// <summary>The records of a type whose name contains the text. The name also holds the business code.</summary>
    Task<IReadOnlyCollection<Guid>> SearchAsync(string recordType, string text, CancellationToken ct);
}

public sealed record RecordName(string Name, Guid OpenId);
