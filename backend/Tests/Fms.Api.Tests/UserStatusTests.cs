using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Npgsql;

namespace Fms.Api.Tests;

public sealed class UserStatusTests
{
    private readonly DatabaseFixture database;
    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    public UserStatusTests(DatabaseFixture database)
    {
        Assert.SkipUnless(database.IsAvailable, "Set FMS_TEST_DB to run the user status tests.");
        this.database = database;
    }

    [Fact]
    public async Task Blocking_ends_the_open_session_and_unblocking_restores_the_same_rights()
    {
        var id = await database.CreateAccountAsync(UniqueCode(), "Lecturer");
        using var browser = database.SignIn(id);
        Assert.Equal(HttpStatusCode.OK, await ReadSessionAsync(browser));

        Assert.Equal(HttpStatusCode.NoContent, await SetStatusAsync(id, "BLOCKED"));
        Assert.Equal(HttpStatusCode.NoContent, await SetStatusAsync(id, "BLOCKED"));
        Assert.Equal(HttpStatusCode.Unauthorized, await ReadSessionAsync(browser));
        Assert.Equal(1L, await database.ReadAsync<long>("SELECT count(*) FROM assignments WHERE user_id=@id", id));

        Assert.Equal(HttpStatusCode.NoContent, await SetStatusAsync(id, "ACTIVE"));
        using var returned = database.SignIn(id);
        Assert.Equal(HttpStatusCode.OK, await ReadSessionAsync(returned));

        var history = await database.ReadHistoryAsync(id);
        Assert.Equal(["user.blocked", "user.unblocked"], history.Select(row => row.Action));
        Assert.Equal(("ACTIVE", "BLOCKED"), (ReadStatus(history[0].Old), ReadStatus(history[0].New)));
        Assert.Equal(("BLOCKED", "ACTIVE"), (ReadStatus(history[1].Old), ReadStatus(history[1].New)));
    }

    [Fact]
    public async Task A_change_does_not_wait_for_a_history_row_that_names_the_same_person()
    {
        var id = await database.CreateAccountAsync(UniqueCode(), "Lecturer");

        // The lock that a parallel change takes when its history row or grant points at this person.
        await using var connection = await database.Source.OpenConnectionAsync(Cancel);
        await using var transaction = await connection.BeginTransactionAsync(Cancel);
        await using var reference = new NpgsqlCommand("SELECT 1 FROM users WHERE id=@id FOR KEY SHARE", connection, transaction);
        reference.Parameters.AddWithValue("id", id);
        await reference.ExecuteNonQueryAsync(Cancel);

        var grant = new { role = "Secretary", facultyId = database.OwnFaculty };
        var granted = DatabaseFixture.WriteAsync(database.Admin, HttpMethod.Post, $"/api/v1/users/{id}/assignments", grant);
        Assert.Equal(HttpStatusCode.NoContent, await granted.WaitAsync(TimeSpan.FromSeconds(10), Cancel));
        Assert.Equal(HttpStatusCode.NoContent, await SetStatusAsync(id, "BLOCKED").WaitAsync(TimeSpan.FromSeconds(10), Cancel));
    }

    [Fact]
    public async Task Admin_cannot_block_themselves()
    {
        var id = database.UserFor("Admin");
        using var request = DatabaseFixture.CreateWriteRequest(HttpMethod.Patch, PathFor(id), new { status = "BLOCKED" });
        using var response = await database.Admin.SendAsync(request, Cancel);
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>(Cancel);
        Assert.Equal("Bạn không thể khóa tài khoản của chính mình.", problem.GetProperty("detail").GetString());
        Assert.Empty(await database.ReadHistoryAsync(id));
    }

    [Fact]
    public async Task Unknown_status_or_person_is_refused()
    {
        var id = await database.CreateAccountAsync(UniqueCode(), "Lecturer");
        Assert.Equal(HttpStatusCode.BadRequest, await SetStatusAsync(id, "blocked"));
        Assert.Equal(HttpStatusCode.BadRequest, await SetStatusAsync(id, null));
        Assert.Equal(HttpStatusCode.NotFound, await SetStatusAsync(Guid.NewGuid(), "BLOCKED"));
        Assert.Empty(await database.ReadHistoryAsync(id));
    }

    private Task<HttpStatusCode> SetStatusAsync(Guid id, string? status) =>
        DatabaseFixture.WriteAsync(database.Admin, HttpMethod.Patch, PathFor(id), new { status });

    private static async Task<HttpStatusCode> ReadSessionAsync(HttpClient browser)
    {
        using var response = await browser.GetAsync("/api/v1/auth/me", Cancel);
        return response.StatusCode;
    }

    private static string PathFor(Guid id) => $"/api/v1/users/{id}/status";
    private static string? ReadStatus(JsonElement? value) => value!.Value.GetProperty("status").GetString();
    private static string UniqueCode() => $"test-{Guid.NewGuid():N}";
}
