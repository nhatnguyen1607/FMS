using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Fms.Accounts.Data;
using Microsoft.Extensions.DependencyInjection;

namespace Fms.Api.Tests;

public class PermissionTests
{
    private const string Period = "academicYear=2026-2027&semester=1";
    private readonly DatabaseFixture database;
    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    public PermissionTests(DatabaseFixture database)
    {
        Assert.SkipUnless(database.IsAvailable, "Set FMS_TEST_DB to run the permission tests.");
        this.database = database;
    }

    [Theory]
    [InlineData("/api/v1/auth/me")]
    [InlineData("/api/v1/administration/overview")]
    [InlineData("/api/v1/dashboard/summary")]
    [InlineData("/api/v1/dashboard/workload-by-department")]
    [InlineData("/api/v1/dashboard/early-warnings")]
    [InlineData("/api/v1/dashboard/pending-approvals")]
    public async Task Anonymous_visitors_cannot_read(string path)
    {
        using var browser = database.CreateBrowser();

        Assert.Equal(HttpStatusCode.Unauthorized, (await browser.GetAsync(path, Cancel)).StatusCode);
    }

    [Fact]
    public async Task Wrong_credentials_get_the_same_answer()
    {
        var knownAccount = await RejectedLoginAsync("test-dean");
        var unknownAccount = await RejectedLoginAsync("no-such-account");

        Assert.NotEmpty(knownAccount);
        Assert.Equal(knownAccount, unknownAccount);
    }

    private async Task<string> RejectedLoginAsync(string login)
    {
        using var browser = database.CreateBrowser();
        using var response = await browser.PostAsJsonAsync("/api/v1/auth/login", new { login, password = "wrong" }, Cancel);
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        var answer = await response.Content.ReadFromJsonAsync<Dictionary<string, object>>(Cancel);
        answer!.Remove("traceId");
        return string.Join('\n', answer);
    }

    [Theory]
    [InlineData("/api/v1/administration/overview")]
    [InlineData($"/api/v1/dashboard/pending-approvals?{Period}")]
    public async Task Lecturer_cannot_read_faculty_management_data(string path) =>
        Assert.Equal(HttpStatusCode.Forbidden, (await database.Lecturer.GetAsync(path, Cancel)).StatusCode);

    [Fact]
    public async Task Dean_sees_only_their_own_faculty()
    {
        var overview = await database.Dean.GetFromJsonAsync<JsonElement>("/api/v1/administration/overview", Cancel);

        var faculty = Assert.Single(overview.GetProperty("faculties").EnumerateArray());
        Assert.Equal(database.OwnFaculty, faculty.GetProperty("id").GetGuid());
    }

    [Fact]
    public async Task Dean_cannot_read_a_department_of_another_faculty()
    {
        var response = await database.Dean.GetAsync(
            $"/api/v1/dashboard/early-warnings?{Period}&departmentId={database.OtherDepartment}", Cancel);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Dean_cannot_grant_roles_in_another_faculty() =>
        Assert.Equal(HttpStatusCode.Forbidden, await GrantLecturerAsync(database.OtherFaculty, "Secretary"));

    [Fact]
    public async Task Dean_cannot_grant_the_dean_role() =>
        Assert.Equal(HttpStatusCode.Forbidden, await GrantLecturerAsync(database.OwnFaculty, "Dean"));

    [Fact]
    public async Task Revoking_the_last_role_ends_the_session()
    {
        var username = $"test-revoked-{Guid.NewGuid():N}";
        var accountId = await database.CreateAccountAsync(username, "Lecturer");
        using var browser = await database.SignInAsync(username);
        var accounts = database.Services.GetRequiredService<AccountStore>();
        var session = await accounts.FindSessionAsync(accountId, null, Cancel);

        await accounts.RevokeAsync(session!.Active!.Id, null, Cancel);

        Assert.Equal(HttpStatusCode.Unauthorized, (await browser.GetAsync("/api/v1/auth/me", Cancel)).StatusCode);
    }

    private async Task<HttpStatusCode> GrantLecturerAsync(Guid facultyId, string role)
    {
        var login = $"test-grant-{Guid.NewGuid():N}";
        await database.CreateAccountAsync(login, "Lecturer");
        var grant = new { login, facultyId, role };
        using var request = DatabaseFixture.CreateWriteRequest(HttpMethod.Post, "/api/v1/administration/assignments", grant);
        using var response = await database.Dean.SendAsync(request, Cancel);
        return response.StatusCode;
    }
}
