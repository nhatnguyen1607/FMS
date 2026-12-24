namespace Fms.Accounts.Interfaces;

public interface IAccountDirectory
{
    Task<IReadOnlyDictionary<Guid, string>> ReadNamesAsync(Guid[] ids, CancellationToken ct);
}
