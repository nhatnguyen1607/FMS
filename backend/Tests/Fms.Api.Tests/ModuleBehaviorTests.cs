using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Fms.Faculties.Data;
using Microsoft.Extensions.DependencyInjection;

namespace Fms.Api.Tests;

public sealed class ModuleBehaviorTests(DatabaseFixture database)
{
    private const string Administration = "/api/v1/administration";
    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task A_faculty_with_assignments_or_departments_cannot_be_deleted(bool hasAssignment)
    {
        RequireDatabase();
        var faculty = await CreateFacultyAsync();
        if (hasAssignment)
            await database.CreateAccountAsync(UniqueName(), "Lecturer", faculty);
        else
            await database.CreateDepartmentAsync(faculty);

        using var request = DatabaseFixture.CreateWriteRequest(HttpMethod.Delete, $"{Administration}/faculties/{faculty}", null);
        using var response = await database.Admin.SendAsync(request, Cancel);
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    [Fact]
    public async Task Assignment_grant_validates_targets_scope_and_duplicates()
    {
        RequireDatabase();
        var userId = await database.CreateAccountAsync(UniqueName());
        Assert.Equal(HttpStatusCode.NotFound, await GrantAsync(new { userId = Guid.NewGuid(), facultyId = database.OwnFaculty, role = "Lecturer" }));
        Assert.Equal(HttpStatusCode.NotFound, await GrantAsync(new { userId, facultyId = Guid.NewGuid(), role = "Secretary" }));
        Assert.Equal(HttpStatusCode.BadRequest, await GrantAsync(new { userId, role = "Lecturer" }));
        Assert.Equal(HttpStatusCode.BadRequest, await GrantAsync(new { userId, facultyId = database.OwnFaculty, role = "ViceDean" }));
        Assert.Equal(HttpStatusCode.BadRequest, await GrantAsync(new { userId, facultyId = database.OwnFaculty, role = "DepartmentHead" }));
        Assert.Equal(HttpStatusCode.BadRequest, await GrantAsync(new
        {
            userId,
            facultyId = database.OwnFaculty,
            departmentId = database.OtherDepartment,
            role = "DepartmentHead",
        }));

        var grant = new { userId, facultyId = Guid.NewGuid(), departmentId = Guid.NewGuid(), portfolio = "ignored", role = "Admin" };
        Assert.Equal(HttpStatusCode.NoContent, await GrantAsync(grant));
        Assert.Equal(HttpStatusCode.Conflict, await GrantAsync(grant));

        await using var command = database.Source.CreateCommand("SELECT granted_by FROM assignments WHERE user_id=@user AND role='Admin'");
        command.Parameters.AddWithValue("user", userId);
        Assert.Equal(database.UserFor("Admin"), await command.ExecuteScalarAsync(Cancel));

        var departmentGrant = new { userId, facultyId = database.OwnFaculty, departmentId = database.OwnDepartment, role = "DepartmentHead" };
        Assert.Equal(HttpStatusCode.NoContent, await GrantAsync(departmentGrant));
        Assert.Equal(HttpStatusCode.Conflict, await GrantAsync(departmentGrant));
    }

    [Fact]
    public async Task Session_and_overview_use_database_faculty_order_then_role_order()
    {
        RequireDatabase();
        var first = await CreateFacultyAsync($"ổ {UniqueName()}");
        var second = await CreateFacultyAsync($"Z {UniqueName()}");
        var account = await database.CreateAccountAsync(UniqueName(), "Lecturer", second);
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
        var overview = await database.Admin.GetFromJsonAsync<JsonElement>($"{Administration}/overview", Cancel);
        var overviewAccount = Assert.Single(overview.GetProperty("accounts").EnumerateArray(),
            row => row.GetProperty("id").GetGuid() == account);
        Assert.Equal(expected[0], session.GetProperty("activeAssignment").GetProperty("id").GetGuid());
        Assert.Equal(expected, AssignmentIds(session));
        Assert.Equal(expected, AssignmentIds(overviewAccount));
    }

    [Theory]
    [InlineData("POST", "/api/v1/administration/accounts")]
    [InlineData("POST", "/api/v1/auth/login")]
    [InlineData("GET", "/api/v1/dashboard/summary")]
    public async Task Removed_paths_stay_unmapped_with_a_database(string method, string path)
    {
        RequireDatabase();
        using var request = DatabaseFixture.CreateWriteRequest(new HttpMethod(method), path, new { });
        using var response = await database.Admin.SendAsync(request, Cancel);
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    private async Task<HttpStatusCode> GrantAsync(object grant)
    {
        using var request = DatabaseFixture.CreateWriteRequest(HttpMethod.Post, $"{Administration}/assignments", grant);
        using var response = await database.Admin.SendAsync(request, Cancel);
        return response.StatusCode;
    }

    private void RequireDatabase() => Assert.SkipUnless(database.IsAvailable, "Set FMS_TEST_DB to run the module tests.");

    private async Task<Guid> CreateFacultyAsync(string? name = null)
    {
        var faculty = await database.Services.GetRequiredService<FacultyStore>().SaveFacultyAsync(null, name ?? UniqueName(), Cancel);
        return faculty!.Id;
    }

    private static IEnumerable<Guid> AssignmentIds(JsonElement account) =>
        account.GetProperty("assignments").EnumerateArray().Select(row => row.GetProperty("id").GetGuid());

    private static string UniqueName() => $"test-{Guid.NewGuid():N}";
}
