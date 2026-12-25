using System.Net;
using Fms.Accounts.Data;
using Fms.Testing;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace Fms.Api.Tests;

public sealed class FirstAdminTests(DatabaseFixture database)
{
    private const string Email = "first.admin@example.test";
    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    [Fact]
    public async Task A_new_person_gets_admin_once_and_signs_in_with_their_google_name()
    {
        await using var temporary = await CreateDatabaseAsync();
        await using (var first = new ApiFactory(temporary.ConnectionString, firstAdminEmail: $"  {Email.ToUpperInvariant()} "))
        {
            var source = first.Services.GetRequiredService<NpgsqlDataSource>();
            Assert.Equal([(Email, Email)], await ReadAdminsAsync(source));
            await using var history = source.CreateCommand("""
                SELECT count(*) FROM audit_logs l JOIN assignments a ON a.id=l.record_id
                WHERE l.action='assignment.granted' AND l.record_type='assignments' AND l.user_id IS NULL
                    AND l.old_value IS NULL AND l.new_value->>'role'='Admin' AND l.new_value->>'userId'=a.user_id::text
                """);
            Assert.Equal(1L, await history.ExecuteScalarAsync(Cancel));
        }

        await using var second = new ApiFactory(temporary.ConnectionString, firstAdminEmail: "someone.else@example.test");
        var database = second.Services.GetRequiredService<NpgsqlDataSource>();
        Assert.Equal([(Email, Email)], await ReadAdminsAsync(database));
        await using var counts = database.CreateCommand("SELECT (SELECT count(*) FROM users) + (SELECT count(*) FROM audit_logs WHERE record_type<>'semesters')");
        Assert.Equal(2L, await counts.ExecuteScalarAsync(Cancel));

        var accounts = second.Services.GetRequiredService<AccountStore>();
        var identity = await accounts.SignInWithGoogleAsync("subject", Email, "Google name", IPAddress.Loopback, Cancel);
        var session = await accounts.FindSessionAsync(identity!.Id, null, Cancel);
        Assert.Equal(("Google name", "Admin"), (session!.Name, session.ActiveAssignment.Role));
    }

    [Fact]
    public async Task An_existing_person_keeps_their_name()
    {
        await using var temporary = await CreateDatabaseAsync();
        await using (var before = new ApiFactory(temporary.ConnectionString))
        {
            await using var insert = before.Services.GetRequiredService<NpgsqlDataSource>().CreateCommand(
                "INSERT INTO users (email, full_name) VALUES (@email, 'Existing person')");
            insert.Parameters.AddWithValue("email", Email);
            await insert.ExecuteNonQueryAsync(Cancel);
        }
        await using var api = new ApiFactory(temporary.ConnectionString, firstAdminEmail: Email);
        Assert.Equal([(Email, "Existing person")], await ReadAdminsAsync(api.Services.GetRequiredService<NpgsqlDataSource>()));
    }

    [Fact]
    public async Task A_blocked_person_is_unblocked_so_that_somebody_can_sign_in()
    {
        await using var temporary = await CreateDatabaseAsync();
        await using (var before = new ApiFactory(temporary.ConnectionString))
        {
            await using var insert = before.Services.GetRequiredService<NpgsqlDataSource>().CreateCommand(
                "INSERT INTO users (email, full_name, status) VALUES (@email, 'Blocked person', 'BLOCKED')");
            insert.Parameters.AddWithValue("email", Email);
            await insert.ExecuteNonQueryAsync(Cancel);
        }
        await using var api = new ApiFactory(temporary.ConnectionString, firstAdminEmail: Email);
        await using var read = api.Services.GetRequiredService<NpgsqlDataSource>().CreateCommand("""
            SELECT u.status || ' ' || (SELECT count(*) FROM audit_logs WHERE action='user.unblocked' AND record_id=u.id)
            FROM users u JOIN assignments a ON a.user_id=u.id WHERE a.role='Admin'
            """);
        Assert.Equal("ACTIVE 1", await read.ExecuteScalarAsync(Cancel));
    }

    [Fact]
    public async Task An_empty_setting_creates_nobody()
    {
        await using var temporary = await CreateDatabaseAsync();
        await using var api = new ApiFactory(temporary.ConnectionString, firstAdminEmail: "  ");
        Assert.Empty(await ReadAdminsAsync(api.Services.GetRequiredService<NpgsqlDataSource>()));
    }

    [Theory]
    [InlineData("not-an-email")]
    [InlineData("Someone <first.admin@example.test>")]
    [InlineData("first.admin@example.test,second@example.test")]
    public async Task A_value_that_is_not_an_email_stops_the_start_without_printing_it(string value)
    {
        await using var temporary = await CreateDatabaseAsync();
        await using var api = new ApiFactory(temporary.ConnectionString, firstAdminEmail: value);
        var error = Assert.Throws<InvalidOperationException>(() => api.Services);
        Assert.Equal("Auth:FirstAdminEmail is not an email address.", error.Message);
        await using var source = NpgsqlDataSource.Create(temporary.ConnectionString);
        Assert.Empty(await ReadAdminsAsync(source));
    }

    private static async Task<List<(string Email, string Name)>> ReadAdminsAsync(NpgsqlDataSource source)
    {
        await using var command = source.CreateCommand(
            "SELECT u.email,u.full_name FROM users u JOIN assignments a ON a.user_id=u.id WHERE a.role='Admin'");
        await using var reader = await command.ExecuteReaderAsync(Cancel);
        var admins = new List<(string, string)>();
        while (await reader.ReadAsync(Cancel)) admins.Add((reader.GetString(0), reader.GetString(1)));
        return admins;
    }

    private Task<TemporaryDatabase> CreateDatabaseAsync()
    {
        Assert.SkipUnless(database.IsAvailable, "Set FMS_TEST_DB to run the first admin tests.");
        return database.CreateDatabaseAsync();
    }
}
