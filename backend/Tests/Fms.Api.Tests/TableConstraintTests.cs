using Npgsql;

namespace Fms.Api.Tests;

/// <summary>Breaks one rule of the tables at a time, starting from rows that follow all of them.</summary>
public abstract class TableConstraintTests(DatabaseFixture database, string validRows, string[] rowIds)
{
    protected static CancellationToken Cancel => TestContext.Current.CancellationToken;

    protected async Task AssertRefusedAsync(string constraint, string sql)
    {
        await using var transaction = await BeginWithValidRowsAsync();
        var error = await Assert.ThrowsAsync<PostgresException>(() => ExecuteAsync(transaction, sql));
        Assert.Equal(constraint, error.ConstraintName);
    }

    protected async Task<TestTransaction> BeginWithValidRowsAsync()
    {
        Assert.SkipUnless(database.IsAvailable, "Set FMS_TEST_DB to run the module table tests.");
        var connection = await database.Source.OpenConnectionAsync(Cancel);
        var transaction = new TestTransaction(connection, await connection.BeginTransactionAsync(Cancel), CreateIds());
        await ExecuteAsync(transaction, validRows);
        return transaction;
    }

    private Dictionary<string, Guid> CreateIds()
    {
        var ids = rowIds.Append("missing").ToDictionary(name => name, _ => Guid.NewGuid());
        ids.Add("faculty", database.OwnFaculty);
        ids.Add("department", database.OwnDepartment);
        ids.Add("lecturer", database.UserFor("Lecturer"));
        ids.Add("other", database.UserFor("Dean"));
        return ids;
    }

    protected static async Task<int> ExecuteAsync(TestTransaction transaction, string sql)
    {
        await using var command = CreateCommand(transaction, sql);
        return await command.ExecuteNonQueryAsync(Cancel);
    }

    protected static NpgsqlCommand CreateCommand(TestTransaction transaction, string sql)
    {
        var command = new NpgsqlCommand(sql, transaction.Connection, transaction.Transaction);
        foreach (var (name, id) in transaction.Ids) command.Parameters.AddWithValue(name, id);
        return command;
    }

    /// <summary>Everything a test writes is rolled back when it ends.</summary>
    protected sealed record TestTransaction(NpgsqlConnection Connection, NpgsqlTransaction Transaction,
        Dictionary<string, Guid> Ids) : IAsyncDisposable
    {
        public async ValueTask DisposeAsync()
        {
            await Transaction.DisposeAsync();
            await Connection.DisposeAsync();
        }
    }
}
