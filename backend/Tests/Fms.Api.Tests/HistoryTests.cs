using System.Net;
using System.Text.Json;
using Fms.Testing;
using Npgsql;

namespace Fms.Api.Tests;

public sealed class HistoryTests
{
    private const string Api = "/api/v1";
    private readonly DatabaseFixture database;
    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    public HistoryTests(DatabaseFixture database)
    {
        Assert.SkipUnless(database.IsAvailable, "Set FMS_TEST_DB to run the history tests.");
        this.database = database;
    }

    [Fact]
    public async Task Granting_and_revoking_are_recorded()
    {
        var userId = await database.CreateAccountAsync(UniqueName());
        Assert.Equal(HttpStatusCode.NoContent, await WriteAsync(HttpMethod.Post, $"{Api}/users/{userId}/assignments",
            new { role = "ViceDean", facultyId = database.OwnFaculty, portfolio = "training" }));
        var id = await database.ReadAsync<Guid>("SELECT id FROM assignments WHERE user_id=@id", userId);
        Assert.Equal(HttpStatusCode.NoContent, await WriteAsync(HttpMethod.Delete, $"{Api}/assignments/{id}"));

        var history = await ReadAdminHistoryAsync(id, "assignments", "assignment.granted", "assignment.revoked");
        var assignment = new { userId, role = "ViceDean", facultyId = database.OwnFaculty, departmentId = (Guid?)null, portfolio = "training" };
        AssertJson(null, history[0].Old);
        AssertJson(assignment, history[0].New);
        AssertJson(assignment, history[1].Old);
        AssertJson(null, history[1].New);
    }

    [Fact]
    public async Task Refused_changes_write_nothing()
    {
        var faculty = await database.CreateFacultyAsync();
        var user = await database.CreateAccountAsync(UniqueName(), "Lecturer", faculty);
        var assignment = await database.ReadAsync<Guid>("SELECT id FROM assignments WHERE user_id=@id", user);

        Assert.Equal(HttpStatusCode.Conflict, await WriteAsync(HttpMethod.Post, $"{Api}/users/{user}/assignments",
            new { role = "Lecturer", facultyId = faculty }));
        Assert.Equal(HttpStatusCode.Forbidden, await WriteAsync(HttpMethod.Delete, $"{Api}/assignments/{assignment}", browser: database.Dean));
        Assert.Equal(HttpStatusCode.Forbidden, await WriteAsync(HttpMethod.Patch, $"{Api}/users/{user}/status",
            new { status = "BLOCKED" }, database.Dean));

        foreach (var record in new[] { user, assignment })
            Assert.Empty(await database.ReadHistoryAsync(record));
    }

    [Fact]
    public async Task A_change_is_undone_when_its_history_cannot_be_written()
    {
        await using var separate = new DatabaseFixture();
        await separate.InitializeAsync();
        var faculty = await separate.CreateFacultyAsync("Unchanged faculty");
        var user = await separate.CreateAccountAsync("unchanged", "Lecturer", faculty);
        var assignment = await separate.ReadAsync<Guid>("SELECT id FROM assignments WHERE user_id=@id", user);
        await using (var refuse = separate.Source.CreateCommand("""
            CREATE TRIGGER refuse_history BEFORE INSERT ON audit_logs FOR EACH ROW EXECUTE FUNCTION refuse_audit_log_change()
            """))
            await refuse.ExecuteNonQueryAsync(Cancel);
        var before = await ReadPeopleAsync(separate.Source);

        foreach (var (method, path, body) in new (HttpMethod, string, object?)[]
        {
            (HttpMethod.Patch, $"users/{user}/status", new { status = "BLOCKED" }),
            (HttpMethod.Post, $"users/{user}/assignments", new { role = "Secretary", facultyId = faculty }),
            (HttpMethod.Delete, $"assignments/{assignment}", null),
        })
            Assert.Equal(HttpStatusCode.InternalServerError, await WriteAsync(method, $"{Api}/{path}", body, separate.Admin));

        Assert.Equal(before, await ReadPeopleAsync(separate.Source));
    }

    private static async Task<string> ReadPeopleAsync(NpgsqlDataSource source)
    {
        await using var command = source.CreateCommand("""
            SELECT concat(
                (SELECT jsonb_agg(to_jsonb(u) ORDER BY u.id) FROM users u),
                (SELECT jsonb_agg(to_jsonb(a) ORDER BY a.id) FROM assignments a))
            """);
        return (string)(await command.ExecuteScalarAsync(Cancel))!;
    }

    private async Task<List<DatabaseFixture.HistoryRow>> ReadAdminHistoryAsync(Guid id, string recordType, params string[] actions)
    {
        var history = await database.ReadHistoryAsync(id);
        Assert.Equal(actions, history.Select(row => row.Action));
        Assert.All(history, row => Assert.Equal((database.UserFor("Admin"), recordType, ApiFactory.CallerAddress),
            (row.UserId!.Value, row.RecordType, row.Address!)));
        return history;
    }

    private static void AssertJson(object? expected, JsonElement? actual)
    {
        if (expected is null) Assert.Null(actual);
        else Assert.True(JsonElement.DeepEquals(JsonSerializer.SerializeToElement(expected), actual!.Value), actual.ToString());
    }

    private Task<HttpStatusCode> WriteAsync(HttpMethod method, string path, object? body = null, HttpClient? browser = null) =>
        DatabaseFixture.WriteAsync(browser ?? database.Admin, method, path, body);

    private static string UniqueName() => $"test-{Guid.NewGuid():N}";
}
