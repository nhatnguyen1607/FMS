using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Fms.Accounts.Data;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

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

    [Fact]
    public void Session_ends_after_an_hour_without_a_request_and_not_while_the_person_works()
    {
        var session = database.Services.GetRequiredService<IOptionsMonitor<CookieAuthenticationOptions>>()
            .Get(CookieAuthenticationDefaults.AuthenticationScheme);
        Assert.Equal((TimeSpan.FromHours(1), true), (session.ExpireTimeSpan, session.SlidingExpiration));
    }

    [Fact]
    public async Task Grant_rechecks_the_admin_after_revocation()
    {
        var caller = await database.CreateAccountAsync(UniqueCode());
        var assignment = await database.AddAssignmentAsync(caller, "Admin");
        var target = await database.CreateAccountAsync(UniqueCode());
        var store = database.Services.GetRequiredService<AccessStore>();
        Task<GrantResult> GrantAsync() => store.GrantAsync(target, new("Secretary", database.OwnFaculty, null, null), new(caller, null), Cancel);

        Assert.Equal(HttpStatusCode.NoContent, await RevokeAsync(database.Admin, assignment));
        Assert.Equal(GrantResult.Forbidden, await GrantAsync());
        Assert.Equal(0L, await database.ReadAsync<long>("SELECT count(*) FROM assignments WHERE user_id=@id", target));
        await database.AddAssignmentAsync(caller, "Admin");
        Assert.Equal(GrantResult.Granted, await GrantAsync());
    }

    [Fact]
    public async Task A_stale_tab_cannot_write_in_the_remaining_role()
    {
        var person = await database.CreateAccountAsync(UniqueCode(), "Admin");
        var old = await database.AddAssignmentAsync(person, "Lecturer");
        var current = await database.ReadAsync<Guid>("SELECT id FROM assignments WHERE user_id=@id AND role='Admin'", person);
        using var browser = database.SignIn(person);
        Assert.Equal(HttpStatusCode.NoContent, await RevokeAsync(database.Admin, old));
        var target = await database.CreateAccountAsync(UniqueCode());
        var path = $"{Api}/users/{target}/assignments";
        var grant = new { role = "Secretary", facultyId = database.OwnFaculty };
        browser.DefaultRequestHeaders.Add("X-FMS-Assignment", old.ToString());
        using var request = DatabaseFixture.CreateWriteRequest(HttpMethod.Post, path, grant);
        using var response = await browser.SendAsync(request, Cancel);
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>(Cancel);
        Assert.Equal("Vai trò của tab này đã thay đổi. Hãy tải lại trang rồi thử lại.", body.GetProperty("detail").GetString());
        Assert.Equal(HttpStatusCode.OK, await DatabaseFixture.WriteAsync(browser, HttpMethod.Post, Auth + "/scope", new { assignmentId = current }));
        browser.DefaultRequestHeaders.Remove("X-FMS-Assignment");
        browser.DefaultRequestHeaders.Add("X-FMS-Assignment", current.ToString());
        Assert.Equal(HttpStatusCode.NoContent, await DatabaseFixture.WriteAsync(browser, HttpMethod.Post, path, grant));
    }

    [Fact]
    public async Task Two_tabs_work_in_two_roles_of_the_same_person_only()
    {
        var faculty = await database.CreateFacultyAsync();
        var person = await database.CreateAccountAsync($"tabs-{Guid.NewGuid():N}", "Dean", faculty);
        var lecturer = await database.AddAssignmentAsync(person, "Lecturer", faculty);
        var foreign = await database.AddAssignmentAsync(await database.CreateAccountAsync($"tabs-{Guid.NewGuid():N}"), "Admin");
        var browser = database.SignIn(person);
        async Task<string?> ReadRoleAsync(Guid? tab, string query = "")
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, $"{Auth}/me{query}");
            if (tab is { } id) request.Headers.Add("X-FMS-Assignment", id.ToString());
            using var response = await browser.SendAsync(request, Cancel);
            return (await response.Content.ReadFromJsonAsync<JsonElement>(Cancel)).GetProperty("activeAssignment").GetProperty("role").GetString();
        }

        Assert.Equal("Dean", await ReadRoleAsync(null));
        Assert.Equal("Lecturer", await ReadRoleAsync(lecturer));
        Assert.Equal("Lecturer", await ReadRoleAsync(null, $"?assignment={lecturer}"));
        Assert.Equal("Dean", await ReadRoleAsync(null));
        Assert.Equal("Dean", await ReadRoleAsync(foreign));
    }

    [Theory]
    [InlineData("GET", Auth + "/me")]
    [InlineData("POST", Auth + "/scope")]
    [InlineData("POST", Auth + "/logout")]
    [InlineData("GET", Api + "/faculties")]
    [InlineData("GET", Api + "/departments")]
    [InlineData("GET", Api + "/users")]
    [InlineData("PATCH", Api + "/users/00000000-0000-0000-0000-000000000001/status")]
    [InlineData("POST", Api + "/users/00000000-0000-0000-0000-000000000001/assignments")]
    [InlineData("DELETE", Api + "/assignments/00000000-0000-0000-0000-000000000001")]
    [InlineData("GET", Api + "/lecturers")]
    [InlineData("GET", Api + "/lecturers/departments")]
    [InlineData("GET", Api + "/lecturers/00000000-0000-0000-0000-000000000001")]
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

    [Fact]
    public async Task Dean_grants_and_revokes_nothing_not_even_a_department_head()
    {
        var userId = await database.CreateAccountAsync(UniqueCode(), "Lecturer", membership: database.OwnDepartment);
        foreach (var role in new[] { "DepartmentHead", "Lecturer", "Secretary", "Dean", "Admin" })
            Assert.Equal(HttpStatusCode.Forbidden, await DatabaseFixture.WriteAsync(database.Dean, HttpMethod.Post,
                $"{Api}/users/{userId}/assignments", new { facultyId = database.OwnFaculty, departmentId = database.OwnDepartment, role }));

        var assignment = await database.ReadAsync<Guid>("SELECT id FROM assignments WHERE user_id=@id", userId);
        Assert.Equal(HttpStatusCode.Forbidden, await RevokeAsync(database.Dean, assignment));
        Assert.Equal(1L, await database.ReadAsync<long>("SELECT count(*) FROM assignments WHERE user_id=@id", userId));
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

    private static async Task<HttpStatusCode> RevokeAsync(HttpClient browser, Guid id)
    {
        using var request = DatabaseFixture.CreateWriteRequest(HttpMethod.Delete, $"{Api}/assignments/{id}", null);
        using var response = await browser.SendAsync(request, Cancel);
        return response.StatusCode;
    }

    private static string UniqueCode() => $"test-{Guid.NewGuid():N}";
}
