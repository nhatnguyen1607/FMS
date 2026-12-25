using System.Net;
using Fms.Accounts.Data;
using Npgsql;

namespace Fms.Api.Tests;

public sealed class AdminSafetyTests(DatabaseFixture shared)
{
    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    [Theory]
    [InlineData(true, true)]
    [InlineData(false, false)]
    [InlineData(true, false)]
    public async Task Two_admins_cannot_remove_each_other_at_the_same_moment(bool firstBlocks, bool secondBlocks)
    {
        Assert.SkipUnless(shared.IsAvailable, "Set FMS_TEST_DB to run the admin safety tests.");
        await using var database = new DatabaseFixture();
        await database.InitializeAsync();
        var first = database.UserFor("Admin");
        var second = await database.CreateAccountAsync("second-admin", "Admin");
        using var secondBrowser = database.SignIn(second);

        // Hold the lock until both requests have passed the session check and wait for it.
        await using var connection = await database.Source.OpenConnectionAsync(Cancel);
        await using var transaction = await connection.BeginTransactionAsync(Cancel);
        await using var hold = new NpgsqlCommand("SELECT pg_advisory_xact_lock(@id)", connection, transaction);
        hold.Parameters.AddWithValue("id", AccessStore.AdminLockId);
        await hold.ExecuteNonQueryAsync(Cancel);
        var requests = new[]
        {
            RemoveAsync(database, database.Admin, second, firstBlocks),
            RemoveAsync(database, secondBrowser, first, secondBlocks),
        };
        await WaitForBothAsync(connection, transaction);
        await transaction.RollbackAsync(Cancel);

        var statuses = await Task.WhenAll(requests);
        Assert.Equal([HttpStatusCode.NoContent, HttpStatusCode.Forbidden], statuses.Order());
        await using var remaining = database.Source.CreateCommand("""
            SELECT count(*) FROM users u JOIN assignments a ON a.user_id=u.id WHERE a.role='Admin' AND u.status='ACTIVE'
            """);
        Assert.Equal(1L, await remaining.ExecuteScalarAsync(Cancel));
        await using var history = database.Source.CreateCommand("SELECT count(*) FROM audit_logs WHERE record_type<>'semesters'");
        Assert.Equal(1L, await history.ExecuteScalarAsync(Cancel));
    }

    private static async Task<HttpStatusCode> RemoveAsync(DatabaseFixture database, HttpClient browser, Guid admin, bool block)
    {
        if (block)
            return await DatabaseFixture.WriteAsync(browser, HttpMethod.Patch, $"/api/v1/users/{admin}/status", new { status = "BLOCKED" });
        var assignment = await database.ReadAsync<Guid>("SELECT id FROM assignments WHERE user_id=@id AND role='Admin'", admin);
        return await DatabaseFixture.WriteAsync(browser, HttpMethod.Delete, $"/api/v1/assignments/{assignment}");
    }

    private static async Task WaitForBothAsync(NpgsqlConnection connection, NpgsqlTransaction transaction)
    {
        await using var waiting = new NpgsqlCommand("""
            SELECT count(*) FROM pg_locks WHERE locktype='advisory' AND NOT granted
                AND database=(SELECT oid FROM pg_database WHERE datname=current_database())
            """, connection, transaction);
        for (var attempt = 0; attempt < 200; attempt++)
        {
            if ((long)(await waiting.ExecuteScalarAsync(Cancel))! == 2) return;
            await Task.Delay(50, Cancel);
        }
        Assert.Fail("Both requests should wait for the admin lock.");
    }
}
