using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Fms.Accounts.Data;
using Microsoft.Extensions.DependencyInjection;

namespace Fms.Api.Tests;

public class PermissionTests
{
    private const string Auth = "/api/v1/auth";
    private const string Api = "/api/v1";
    private readonly DatabaseFixture database;
    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    public PermissionTests(DatabaseFixture database)
    {
        Assert.SkipUnless(database.IsAvailable, "Set FMS_TEST_DB to run the permission tests.");
        this.database = database;
    }

    [Theory]
    [InlineData("GET", Auth + "/me")]
    [InlineData("POST", Auth + "/scope")]
    [InlineData("POST", Auth + "/logout")]
    [InlineData("GET", Api + "/faculties")]
    [InlineData("POST", Api + "/faculties")]
    [InlineData("PUT", Api + "/faculties/00000000-0000-0000-0000-000000000001")]
    [InlineData("DELETE", Api + "/faculties/00000000-0000-0000-0000-000000000001")]
    [InlineData("GET", Api + "/departments")]
    [InlineData("POST", Api + "/departments")]
    [InlineData("PUT", Api + "/departments/00000000-0000-0000-0000-000000000001")]
    [InlineData("DELETE", Api + "/departments/00000000-0000-0000-0000-000000000001")]
    [InlineData("GET", Api + "/users")]
    [InlineData("PATCH", Api + "/users/00000000-0000-0000-0000-000000000001/status")]
    [InlineData("POST", Api + "/users/00000000-0000-0000-0000-000000000001/assignments")]
    [InlineData("DELETE", Api + "/assignments/00000000-0000-0000-0000-000000000001")]
    [InlineData("GET", Api + "/lecturers")]
    [InlineData("GET", Api + "/lecturers/departments")]
    [InlineData("GET", Api + "/lecturers/00000000-0000-0000-0000-000000000001")]
    [InlineData("PUT", Api + "/lecturers/00000000-0000-0000-0000-000000000001/titles")]
    [InlineData("PUT", Api + "/lecturers/00000000-0000-0000-0000-000000000001/research")]
    [InlineData("POST", Api + "/lecturers/00000000-0000-0000-0000-000000000001/qualifications")]
    [InlineData("PUT", Api + "/lecturers/00000000-0000-0000-0000-000000000001/qualifications/00000000-0000-0000-0000-000000000002")]
    [InlineData("DELETE", Api + "/lecturers/00000000-0000-0000-0000-000000000001/qualifications/00000000-0000-0000-0000-000000000002")]
    public async Task Anonymous_visitors_cannot_access_protected_endpoints(string method, string path)
    {
        using var browser = database.CreateBrowser();
        using var request = DatabaseFixture.CreateWriteRequest(new HttpMethod(method), path, null);
        using var response = await browser.SendAsync(request, Cancel);
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Dean_sees_only_their_own_faculty_and_departments()
    {
        var faculties = await database.Dean.GetFromJsonAsync<JsonElement>(Api + "/faculties", Cancel);
        var faculty = Assert.Single(faculties.EnumerateArray());
        Assert.Equal(database.OwnFaculty, faculty.GetProperty("id").GetGuid());
        var departments = (await database.Dean.GetFromJsonAsync<JsonElement>(Api + "/departments", Cancel)).EnumerateArray().ToArray();
        Assert.Contains(departments, department => department.GetProperty("id").GetGuid() == database.OwnDepartment);
        Assert.All(departments, department => Assert.Equal(database.OwnFaculty, department.GetProperty("facultyId").GetGuid()));
    }

    [Theory]
    [InlineData("Secretary", true)]
    [InlineData("Dean", false)]
    [InlineData("Admin", false)]
    public async Task Dean_cannot_grant_roles_outside_their_role_or_faculty(string role, bool otherFaculty)
    {
        var userId = await database.CreateAccountAsync(UniqueCode(), "Lecturer");
        var status = await GrantAsDeanAsync(userId, otherFaculty ? database.OtherFaculty : database.OwnFaculty, role);
        Assert.Equal(HttpStatusCode.Forbidden, status);
    }

    [Fact]
    public async Task Dean_cannot_grant_themselves_a_role()
    {
        Assert.Equal(HttpStatusCode.Forbidden, await GrantAsDeanAsync(database.UserFor("Dean"), database.OwnFaculty, "Secretary"));
    }

    [Fact]
    public async Task Dean_only_sees_eligible_people_and_own_assignments()
    {
        var marker = UniqueCode();
        var other = await database.CreateAccountAsync($"{marker}-other", "Lecturer", database.OtherFaculty);
        var otherMember = await database.CreateAccountAsync($"{marker}-other-member", membership: database.OtherDepartment);
        var ownMember = await database.CreateAccountAsync($"{marker}-own-member", membership: database.OwnDepartment);
        var unassigned = await database.CreateAccountAsync($"{marker}-unassigned");
        var ownMemberElsewhere = await database.CreateAccountAsync($"{marker}-own-member-elsewhere", "Lecturer", database.OtherFaculty, membership: database.OwnDepartment);
        var dual = await database.CreateAccountAsync($"{marker}-dual", "Lecturer", database.OtherFaculty);
        var ownAssignment = await database.AddAssignmentAsync(dual, "Secretary");
        var admin = await database.CreateAccountAsync($"{marker}-admin", "Admin", membership: database.OwnDepartment);
        await database.AddAssignmentAsync(admin, "Lecturer");
        var accounts = (await DatabaseFixture.FindUsersAsync(database.Dean, marker)).ToDictionary(a => a.GetProperty("id").GetGuid());

        Assert.DoesNotContain(other, accounts.Keys);
        Assert.DoesNotContain(otherMember, accounts.Keys);
        Assert.DoesNotContain(admin, accounts.Keys);
        Assert.Empty(accounts[ownMember].GetProperty("assignments").EnumerateArray());
        Assert.Empty(accounts[unassigned].GetProperty("assignments").EnumerateArray());
        Assert.False(accounts[unassigned].GetProperty("assignedElsewhere").GetBoolean());
        Assert.Empty(accounts[ownMemberElsewhere].GetProperty("assignments").EnumerateArray());
        Assert.True(accounts[ownMemberElsewhere].GetProperty("assignedElsewhere").GetBoolean());
        Assert.Equal(ownAssignment, Assert.Single(accounts[dual].GetProperty("assignments").EnumerateArray()).GetProperty("id").GetGuid());

        Assert.Equal(HttpStatusCode.NotFound, await GrantAsDeanAsync(other, database.OwnFaculty, "Secretary"));
        Assert.Equal(HttpStatusCode.NotFound, await GrantAsDeanAsync(otherMember, database.OwnFaculty, "Secretary"));
        Assert.Equal(HttpStatusCode.NotFound, await GrantAsDeanAsync(admin, database.OwnFaculty, "Secretary"));
        Assert.Equal(HttpStatusCode.NoContent, await GrantAsDeanAsync(ownMember, database.OwnFaculty, "Secretary"));
        Assert.Equal(HttpStatusCode.NoContent, await GrantAsDeanAsync(unassigned, database.OwnFaculty, "Secretary"));
    }

    [Fact]
    public async Task Dean_cannot_revoke_delegated_roles_held_by_an_admin_or_revoke_a_dean()
    {
        var admin = await database.CreateAccountAsync(UniqueCode(), "Admin");
        var lecturer = await database.AddAssignmentAsync(admin, "Lecturer");
        var dean = await database.CreateAccountAsync(UniqueCode());
        var deanAssignment = await database.AddAssignmentAsync(dean, "Dean");
        Assert.Equal(HttpStatusCode.NotFound, await RevokeAsync(database.Dean, lecturer));
        Assert.Equal(HttpStatusCode.NotFound, await RevokeAsync(database.Dean, deanAssignment));
    }

    [Fact]
    public async Task Admin_cannot_revoke_their_own_admin_assignment()
    {
        var session = await database.Admin.GetFromJsonAsync<JsonElement>(Auth + "/me", Cancel);
        var id = session.GetProperty("activeAssignment").GetProperty("id").GetGuid();
        Assert.Equal(HttpStatusCode.Forbidden, await RevokeAsync(database.Admin, id));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Losing_access_ends_the_session_on_the_next_request(bool blocked)
    {
        var id = await database.CreateAccountAsync(UniqueCode(), "Lecturer");
        using var browser = database.SignIn(id);
        var session = await browser.GetFromJsonAsync<JsonElement>(Auth + "/me", Cancel);
        if (blocked)
        {
            await using var command = database.Source.CreateCommand("UPDATE users SET status='BLOCKED', updated_at = now() WHERE id=@id");
            command.Parameters.AddWithValue("id", id);
            await command.ExecuteNonQueryAsync(Cancel);
        }
        else
        {
            var assignmentId = session.GetProperty("activeAssignment").GetProperty("id").GetGuid();
            Assert.Equal(HttpStatusCode.NoContent, await RevokeAsync(database.Admin, assignmentId));
        }

        using var response = await browser.GetAsync(Auth + "/me", Cancel);
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Switching_assignment_changes_permissions_and_logout_ends_access()
    {
        var id = await database.CreateAccountAsync(UniqueCode(), "Lecturer");
        var adminAssignment = await database.AddAssignmentAsync(id, "Admin");
        using var browser = database.SignIn(id);
        using var before = await browser.GetAsync(Api + "/users", Cancel);
        Assert.Equal(HttpStatusCode.Forbidden, before.StatusCode);
        using var unknown = DatabaseFixture.CreateWriteRequest(HttpMethod.Post, Auth + "/scope", new { assignmentId = Guid.NewGuid() });
        using var denied = await browser.SendAsync(unknown, Cancel);
        Assert.Equal(HttpStatusCode.Forbidden, denied.StatusCode);
        using var scope = DatabaseFixture.CreateWriteRequest(HttpMethod.Post, Auth + "/scope", new { assignmentId = adminAssignment });
        using var switched = await browser.SendAsync(scope, Cancel);
        var session = await switched.Content.ReadFromJsonAsync<JsonElement>(Cancel);
        Assert.Equal(adminAssignment, session.GetProperty("activeAssignment").GetProperty("id").GetGuid());
        using var after = await browser.GetAsync(Api + "/users", Cancel);
        Assert.Equal(HttpStatusCode.OK, after.StatusCode);
        using var logout = DatabaseFixture.CreateWriteRequest(HttpMethod.Post, Auth + "/logout", null);
        using var signedOut = await browser.SendAsync(logout, Cancel);
        Assert.Equal(HttpStatusCode.NoContent, signedOut.StatusCode);
        using var me = await browser.GetAsync(Auth + "/me", Cancel);
        Assert.Equal(HttpStatusCode.Unauthorized, me.StatusCode);
    }

    private async Task<HttpStatusCode> GrantAsDeanAsync(Guid userId, Guid facultyId, string role)
    {
        using var request = DatabaseFixture.CreateWriteRequest(HttpMethod.Post, $"{Api}/users/{userId}/assignments", new { facultyId, role });
        using var response = await database.Dean.SendAsync(request, Cancel);
        return response.StatusCode;
    }

    private static async Task<HttpStatusCode> RevokeAsync(HttpClient browser, Guid id)
    {
        using var request = DatabaseFixture.CreateWriteRequest(HttpMethod.Delete, $"{Api}/assignments/{id}", null);
        using var response = await browser.SendAsync(request, Cancel);
        return response.StatusCode;
    }

    private static string UniqueCode() => $"test-{Guid.NewGuid():N}";
}
