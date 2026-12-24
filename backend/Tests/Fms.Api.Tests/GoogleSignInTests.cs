using Fms.Accounts.Data;
using Microsoft.Extensions.DependencyInjection;

namespace Fms.Api.Tests;

public sealed class GoogleSignInTests(DatabaseFixture database)
{
    private AccountStore Accounts => database.Services.GetRequiredService<AccountStore>();
    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Links_existing_email_and_later_matches_by_google_id()
    {
        RequireDatabase();
        var code = Guid.NewGuid().ToString("N");
        var email = $"{code}@example.test";
        var id = await database.CreateAccountAsync(code, "Lecturer", email: email);
        var linked = await Accounts.SignInWithGoogleAsync(code, $" {email.ToUpperInvariant()} ", "New name", Cancel);
        Assert.Equal(new AccountStore.GoogleIdentity(id, false), linked);
        Assert.Equal(linked, await Accounts.SignInWithGoogleAsync(code, $"new-{email}", null, Cancel));
        Assert.Null(await Accounts.SignInWithGoogleAsync($"other-{code}", email, null, Cancel));
        var session = await Accounts.FindSessionAsync(id, null, Cancel);
        Assert.NotNull(session);
        Assert.Equal((code, email, "Lecturer"), (session.Name, session.Email, session.ActiveAssignment.Role));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("Google name")]
    public async Task Records_a_new_person_without_rights(string? name)
    {
        RequireDatabase();
        var subject = Guid.NewGuid().ToString("N");
        var email = $"{subject}@example.test";
        var identity = await Accounts.SignInWithGoogleAsync(subject, email, name, Cancel);
        Assert.NotNull(identity);
        Assert.False(identity.Blocked);
        Assert.Null(await Accounts.FindSessionAsync(identity.Id, null, Cancel));

        await using var command = database.Source.CreateCommand("SELECT full_name FROM users WHERE id=@id AND email=@email AND google_id=@subject");
        command.Parameters.AddWithValue("id", identity.Id);
        command.Parameters.AddWithValue("email", email);
        command.Parameters.AddWithValue("subject", subject);
        Assert.Equal(name ?? email, await command.ExecuteScalarAsync(Cancel));
    }

    [Fact]
    public async Task A_blocked_person_is_refused()
    {
        RequireDatabase();
        var subject = Guid.NewGuid().ToString("N");
        var email = $"{subject}@example.test";
        var id = await database.CreateAccountAsync(subject, "Lecturer", email: email);
        await Accounts.SignInWithGoogleAsync(subject, email, null, Cancel);
        await using var command = database.Source.CreateCommand("UPDATE users SET status='BLOCKED', updated_at = now() WHERE id=@id");
        command.Parameters.AddWithValue("id", id);
        await command.ExecuteNonQueryAsync(Cancel);
        Assert.Equal(new AccountStore.GoogleIdentity(id, true), await Accounts.SignInWithGoogleAsync(subject, email, null, Cancel));
        Assert.Null(await Accounts.FindSessionAsync(id, null, Cancel));
    }

    [Fact]
    public async Task Concurrent_first_sign_ins_record_one_person()
    {
        RequireDatabase();
        var subject = Guid.NewGuid().ToString("N");
        var email = $"{subject}@example.test";
        var identities = await Task.WhenAll(
            Accounts.SignInWithGoogleAsync(subject, email, null, Cancel),
            Accounts.SignInWithGoogleAsync(subject, email, null, Cancel));
        Assert.NotNull(identities[0]);
        Assert.Equal(identities[0], identities[1]);
        await using var command = database.Source.CreateCommand("SELECT count(*) FROM users WHERE google_id=@subject OR email=@email");
        command.Parameters.AddWithValue("subject", subject);
        command.Parameters.AddWithValue("email", email);
        Assert.Equal(1L, await command.ExecuteScalarAsync(Cancel));
    }

    private void RequireDatabase() => Assert.SkipUnless(database.IsAvailable, "Set FMS_TEST_DB to run the Google identity tests.");
}
