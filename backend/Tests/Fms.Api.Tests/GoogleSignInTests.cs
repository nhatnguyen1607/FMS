using System.Net;
using Fms.Accounts.Data;
using Microsoft.Extensions.DependencyInjection;

namespace Fms.Api.Tests;

public sealed class GoogleSignInTests(DatabaseFixture database)
{
    private AccountStore Accounts => database.Services.GetRequiredService<AccountStore>();
    private static readonly IPAddress Caller = IPAddress.Parse("198.51.100.4");
    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Links_existing_email_and_later_matches_by_google_id()
    {
        RequireDatabase();
        var code = Guid.NewGuid().ToString("N");
        var email = $"{code}@example.test";
        var id = await database.CreateAccountAsync(code, "Lecturer", email: email);
        var linked = await Accounts.SignInWithGoogleAsync(code, $" {email.ToUpperInvariant()} ", "New name", Caller, Cancel);
        Assert.Equal(new AccountStore.GoogleIdentity(id, false), linked);
        Assert.Equal(linked, await Accounts.SignInWithGoogleAsync(code, $"new-{email}", null, Caller, Cancel));
        Assert.Null(await Accounts.SignInWithGoogleAsync($"other-{code}", email, null, Caller, Cancel));
        var session = await Accounts.FindSessionAsync(id, null, Cancel);
        Assert.NotNull(session);
        Assert.Equal((code, email, "Lecturer"), (session.Name, session.Email, session.ActiveAssignment.Role));

        var history = Assert.Single(await database.ReadHistoryAsync(id));
        Assert.Equal(("user.first_sign_in", id, "users"), (history.Action, history.UserId, history.RecordType));
        Assert.Equal(Caller, history.Address);
        Assert.Equal(code, history.Old!.Value.GetProperty("name").GetString());
        Assert.Equal(["email", "name"], history.New!.Value.EnumerateObject().Select(field => field.Name).Order());
    }

    [Theory]
    [InlineData(null)]
    [InlineData("Google name")]
    public async Task Records_a_new_person_without_rights(string? name)
    {
        RequireDatabase();
        var subject = Guid.NewGuid().ToString("N");
        var email = $"{subject}@example.test";
        var identity = await Accounts.SignInWithGoogleAsync(subject, email, name, Caller, Cancel);
        Assert.NotNull(identity);
        Assert.False(identity.Blocked);
        Assert.Null(await Accounts.FindSessionAsync(identity.Id, null, Cancel));

        await using var command = database.Source.CreateCommand("SELECT full_name FROM users WHERE id=@id AND email=@email AND google_id=@subject");
        command.Parameters.AddWithValue("id", identity.Id);
        command.Parameters.AddWithValue("email", email);
        command.Parameters.AddWithValue("subject", subject);
        Assert.Equal(name ?? email, await command.ExecuteScalarAsync(Cancel));

        var history = Assert.Single(await database.ReadHistoryAsync(identity.Id));
        Assert.Equal(("user.first_sign_in", identity.Id), (history.Action, history.UserId));
        Assert.Null(history.Old);
        Assert.Equal(name ?? email, history.New!.Value.GetProperty("name").GetString());
        Assert.Equal(["email", "name"], history.New.Value.EnumerateObject().Select(field => field.Name).Order());
    }

    [Fact]
    public async Task A_name_that_is_only_the_email_is_replaced_at_the_first_sign_in()
    {
        RequireDatabase();
        var subject = Guid.NewGuid().ToString("N");
        var email = $"{subject}@example.test";
        var id = await database.CreateAccountAsync(email, "Lecturer", email: email);
        await Accounts.SignInWithGoogleAsync(subject, email, "Google name", Caller, Cancel);
        Assert.Equal("Google name", (await Accounts.FindSessionAsync(id, null, Cancel))!.Name);
        await Accounts.SignInWithGoogleAsync(subject, email, "Another name", Caller, Cancel);
        Assert.Equal("Google name", (await Accounts.FindSessionAsync(id, null, Cancel))!.Name);
        Assert.Single(await database.ReadHistoryAsync(id));
    }

    [Fact]
    public async Task A_blocked_person_is_refused()
    {
        RequireDatabase();
        var subject = Guid.NewGuid().ToString("N");
        var email = $"{subject}@example.test";
        var id = await database.CreateAccountAsync(subject, "Lecturer", email: email);
        await Accounts.SignInWithGoogleAsync(subject, email, null, Caller, Cancel);
        await using var command = database.Source.CreateCommand("UPDATE users SET status='BLOCKED', updated_at = now() WHERE id=@id");
        command.Parameters.AddWithValue("id", id);
        await command.ExecuteNonQueryAsync(Cancel);
        Assert.Equal(new AccountStore.GoogleIdentity(id, true), await Accounts.SignInWithGoogleAsync(subject, email, null, Caller, Cancel));
        Assert.Null(await Accounts.FindSessionAsync(id, null, Cancel));
    }

    [Fact]
    public async Task Concurrent_first_sign_ins_record_one_person()
    {
        RequireDatabase();
        var subject = Guid.NewGuid().ToString("N");
        var email = $"{subject}@example.test";
        var identities = await Task.WhenAll(
            Accounts.SignInWithGoogleAsync(subject, email, null, Caller, Cancel),
            Accounts.SignInWithGoogleAsync(subject, email, null, Caller, Cancel));
        Assert.NotNull(identities[0]);
        Assert.Equal(identities[0], identities[1]);
        await using var command = database.Source.CreateCommand("SELECT count(*) FROM users WHERE google_id=@subject OR email=@email");
        command.Parameters.AddWithValue("subject", subject);
        command.Parameters.AddWithValue("email", email);
        Assert.Equal(1L, await command.ExecuteScalarAsync(Cancel));
        Assert.Single(await database.ReadHistoryAsync(identities[0]!.Id));
    }

    private void RequireDatabase() => Assert.SkipUnless(database.IsAvailable, "Set FMS_TEST_DB to run the Google identity tests.");
}
