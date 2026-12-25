using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace Fms.Api.Tests;

public sealed class ModuleBehaviorTests(DatabaseFixture database)
{
    private const string Api = "/api/v1";
    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Assignment_grant_validates_targets_scope_and_duplicates()
    {
        RequireDatabase();
        var userId = await database.CreateAccountAsync(UniqueName());
        Assert.Equal(HttpStatusCode.NotFound, await GrantAsync(Guid.NewGuid(), new { facultyId = database.OwnFaculty, role = "Lecturer" }));
        Assert.Equal(HttpStatusCode.NotFound, await GrantAsync(userId, new { facultyId = Guid.NewGuid(), role = "Secretary" }));
        Assert.Equal(HttpStatusCode.BadRequest, await GrantAsync(userId, new { role = "Lecturer" }));
        Assert.Equal(HttpStatusCode.BadRequest, await GrantAsync(userId, new { facultyId = database.OwnFaculty, role = "ViceDean" }));
        Assert.Equal(HttpStatusCode.BadRequest, await GrantAsync(userId, new { facultyId = database.OwnFaculty, role = "DepartmentHead" }));
        Assert.Equal(HttpStatusCode.BadRequest, await GrantAsync(userId, new
        {
            facultyId = database.OwnFaculty,
            departmentId = database.OtherDepartment,
            role = "DepartmentHead",
        }));

        var grant = new { facultyId = Guid.NewGuid(), departmentId = Guid.NewGuid(), portfolio = "ignored", role = "Admin" };
        Assert.Equal(HttpStatusCode.NoContent, await GrantAsync(userId, grant));
        Assert.Equal(HttpStatusCode.Conflict, await GrantAsync(userId, grant));

        await using var command = database.Source.CreateCommand("SELECT granted_by FROM assignments WHERE user_id=@user AND role='Admin'");
        command.Parameters.AddWithValue("user", userId);
        Assert.Equal(database.UserFor("Admin"), await command.ExecuteScalarAsync(Cancel));

        var departmentGrant = new { facultyId = database.OwnFaculty, departmentId = database.OwnDepartment, role = "DepartmentHead" };
        Assert.Equal(HttpStatusCode.NoContent, await GrantAsync(userId, departmentGrant));
        Assert.Equal(HttpStatusCode.Conflict, await GrantAsync(userId, departmentGrant));
    }

    [Fact]
    public async Task Session_and_user_list_use_database_faculty_order_then_role_order()
    {
        RequireDatabase();
        var first = await database.CreateFacultyAsync($"ổ {UniqueName()}");
        var second = await database.CreateFacultyAsync($"Z {UniqueName()}");
        var code = UniqueName();
        var account = await database.CreateAccountAsync(code, "Lecturer", second);
        await database.AddAssignmentAsync(account, "Lecturer", first);
        await database.AddAssignmentAsync(account, "Dean", first);
        await using var command = database.Source.CreateCommand("""
            SELECT a.id FROM assignments a JOIN faculties f ON f.id=a.faculty_id
            WHERE a.user_id=@user ORDER BY f.name,a.role,a.id
            """);
        command.Parameters.AddWithValue("user", account);
        var expected = new List<Guid>();
        await using (var rows = await command.ExecuteReaderAsync(Cancel))
            while (await rows.ReadAsync(Cancel)) expected.Add(rows.GetGuid(0));
        Assert.Equal(3, expected.Count);

        using var browser = database.SignIn(account);
        var session = await browser.GetFromJsonAsync<JsonElement>("/api/v1/auth/me", Cancel);
        var listed = Assert.Single(await DatabaseFixture.FindUsersAsync(database.Admin, code));
        Assert.Equal(expected[0], session.GetProperty("activeAssignment").GetProperty("id").GetGuid());
        Assert.Equal(expected, AssignmentIds(session));
        Assert.Equal(expected, AssignmentIds(listed));
    }

    [Theory]
    [InlineData("POST", "/api/v1/administration/accounts")]
    [InlineData("GET", "/api/v1/administration/overview")]
    [InlineData("POST", "/api/v1/administration/assignments")]
    [InlineData("POST", "/api/v1/administration/faculties")]
    [InlineData("POST", "/api/v1/auth/login")]
    [InlineData("GET", "/api/v1/dashboard/summary")]
    public async Task Removed_paths_stay_unmapped_with_a_database(string method, string path)
    {
        RequireDatabase();
        using var request = DatabaseFixture.CreateWriteRequest(new HttpMethod(method), path, new { });
        using var response = await database.Admin.SendAsync(request, Cancel);
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    /// <summary>The offices of the school own this data. FMS only shows it, whatever the role.</summary>
    [Theory]
    [InlineData("POST", "faculties")]
    [InlineData("PUT", "faculties/{0}")]
    [InlineData("DELETE", "faculties/{0}")]
    [InlineData("POST", "departments")]
    [InlineData("PUT", "departments/{0}")]
    [InlineData("DELETE", "departments/{0}")]
    [InlineData("POST", "semesters")]
    [InlineData("POST", "courses")]
    [InlineData("PUT", "courses/{0}")]
    [InlineData("DELETE", "courses/{0}")]
    [InlineData("POST", "teaching-plans/{0}/sections")]
    [InlineData("PUT", "course-sections/{0}")]
    [InlineData("DELETE", "course-sections/{0}")]
    [InlineData("PUT", "lecturers/{0}/titles")]
    public async Task Data_of_the_offices_cannot_be_written(string method, string path)
    {
        RequireDatabase();
        foreach (var role in new[] { "Admin", "Dean", "Secretary", "DepartmentHead" })
        {
            using var request = DatabaseFixture.CreateWriteRequest(new HttpMethod(method),
                $"{Api}/{string.Format(CultureInfo.InvariantCulture, path, database.OwnFaculty)}", new { name = "Changed" });
            using var response = await database.BrowserFor(role).SendAsync(request, Cancel);
            Assert.Contains(response.StatusCode, new[] { HttpStatusCode.MethodNotAllowed, HttpStatusCode.NotFound });
            Assert.Empty(await response.Content.ReadAsStringAsync(Cancel));
        }
    }

    private async Task<HttpStatusCode> GrantAsync(Guid userId, object grant)
    {
        using var request = DatabaseFixture.CreateWriteRequest(HttpMethod.Post, $"{Api}/users/{userId}/assignments", grant);
        using var response = await database.Admin.SendAsync(request, Cancel);
        return response.StatusCode;
    }

    private void RequireDatabase() => Assert.SkipUnless(database.IsAvailable, "Set FMS_TEST_DB to run the module tests.");

    private static IEnumerable<Guid> AssignmentIds(JsonElement account) =>
        account.GetProperty("assignments").EnumerateArray().Select(row => row.GetProperty("id").GetGuid());

    private static string UniqueName() => $"test-{Guid.NewGuid():N}";
}
