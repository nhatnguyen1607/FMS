using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace Fms.Api.Tests;

public sealed class ProfileTests
{
    private const string ProfilePath = "/api/v1/auth/profile";
    private static CancellationToken Cancel => TestContext.Current.CancellationToken;
    private readonly DatabaseFixture database;

    public ProfileTests(DatabaseFixture database)
    {
        Assert.SkipUnless(database.IsAvailable, "Set FMS_TEST_DB to run the profile tests.");
        this.database = database;
    }

    [Fact]
    public async Task Lecturer_sees_their_own_workplace_and_grants()
    {
        var code = $"profile-{Guid.NewGuid():N}";
        var email = $"{code}@example.test";
        const string name = "Profile Lecturer";
        const string googleId = "profile-test-google-subject";
        var date = new DateTime(2026, 1, 2, 3, 4, 5, DateTimeKind.Utc);
        var id = await database.CreateAccountAsync(code, "Lecturer", database.OtherFaculty,
            membership: database.OwnDepartment, email: email);
        using var grant = DatabaseFixture.CreateWriteRequest(HttpMethod.Post, "/api/v1/administration/assignments",
            new { userId = id, facultyId = database.OtherFaculty, role = "Secretary" });
        using var granted = await database.Admin.SendAsync(grant, Cancel);
        Assert.Equal(HttpStatusCode.NoContent, granted.StatusCode);

        await using var setup = database.Source.CreateCommand("""
            UPDATE users SET full_name=@name, google_id=@google, created_at=@date WHERE id=@id;
            UPDATE assignments SET created_at=@date WHERE user_id=@id AND role=@role;
            SELECT f.name,d.name FROM faculties f JOIN departments d ON d.faculty_id=f.id WHERE d.id=@department
            """);
        setup.Parameters.AddWithValue("name", name);
        setup.Parameters.AddWithValue("google", googleId);
        setup.Parameters.AddWithValue("date", date);
        setup.Parameters.AddWithValue("id", id);
        setup.Parameters.AddWithValue("role", "Secretary");
        setup.Parameters.AddWithValue("department", database.OwnDepartment);
        string facultyName;
        string departmentName;
        await using (var reader = await setup.ExecuteReaderAsync(Cancel))
        {
            Assert.True(await reader.ReadAsync(Cancel));
            facultyName = reader.GetString(0);
            departmentName = reader.GetString(1);
        }

        using var browser = database.SignIn(id);
        using var response = await browser.GetAsync($"{ProfilePath}?userId={database.UserFor("Admin")}", Cancel);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.True(response.Headers.CacheControl?.NoStore);
        var body = await response.Content.ReadAsStringAsync(Cancel);
        using var json = JsonDocument.Parse(body);
        var profile = json.RootElement;
        Assert.Equal(id, profile.GetProperty("id").GetGuid());
        Assert.Equal(name, profile.GetProperty("name").GetString());
        Assert.Equal(email, profile.GetProperty("email").GetString());
        Assert.Equal(code, profile.GetProperty("staffCode").GetString());
        Assert.True(profile.GetProperty("googleLinked").GetBoolean());
        Assert.False(profile.TryGetProperty("googleId", out _));
        Assert.DoesNotContain(googleId, body);
        Assert.Equal(date, profile.GetProperty("createdAt").GetDateTime());
        Assert.Equal(facultyName, profile.GetProperty("facultyName").GetString());
        Assert.Equal(departmentName, profile.GetProperty("departmentName").GetString());

        var session = await browser.GetFromJsonAsync<JsonElement>("/api/v1/auth/me", Cancel);
        Assert.Equal("Lecturer", session.GetProperty("activeAssignment").GetProperty("role").GetString());
        var assignments = profile.GetProperty("assignments").EnumerateArray().ToArray();
        Assert.Equal(2, assignments.Length);
        Assert.Equal(session.GetProperty("assignments").EnumerateArray().Select(AssignmentId), assignments.Select(AssignmentId));
        Assert.Equal(JsonValueKind.Null, assignments[0].GetProperty("grantedBy").ValueKind);
        Assert.Equal(date, assignments[1].GetProperty("grantedAt").GetDateTime());
        Assert.Equal("test-Admin", assignments[1].GetProperty("grantedBy").GetString());
    }

    [Fact]
    public async Task Account_without_department_has_no_workplace()
    {
        var profile = await database.BrowserFor("Lecturer").GetFromJsonAsync<JsonElement>(ProfilePath, Cancel);
        Assert.Equal(JsonValueKind.Null, profile.GetProperty("facultyName").ValueKind);
        Assert.Equal(JsonValueKind.Null, profile.GetProperty("departmentName").ValueKind);
        Assert.Equal(JsonValueKind.Null, profile.GetProperty("email").ValueKind);
        Assert.False(profile.GetProperty("googleLinked").GetBoolean());
    }

    private static Guid AssignmentId(JsonElement assignment) => assignment.GetProperty("id").GetGuid();
}
