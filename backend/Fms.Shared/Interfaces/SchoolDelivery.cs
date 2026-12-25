using Npgsql;

namespace Fms.Shared.Interfaces;

/// <summary>Data of the school offices on its way into FMS. Every module saves its own part in the same transaction.</summary>
public sealed record SchoolDelivery(SchoolData Data, NpgsqlConnection Connection, NpgsqlTransaction Transaction)
{
    public NpgsqlCommand CreateCommand(string sql) => new(sql, Connection, Transaction);
}
