using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Fms.Accounts.Data;
using Microsoft.Extensions.DependencyInjection;

namespace Fms.Api.Tests;

public class AdministrationPermissionTests
{
    private const string Api = "/api/v1";
    private static readonly string[] Writes = ["block user", "grant assignment", "revoke assignment"];
    private readonly DatabaseFixture database;
    private AccountStore Accounts => database.Services.GetRequiredService<AccountStore>();
    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    public AdministrationPermissionTests(DatabaseFixture database)
    {
        Assert.SkipUnless(database.IsAvailable, "Set FMS_TEST_DB to run the permission tests.");
        this.database = database;
    }

    public static TheoryData<string, bool> ReadAccess => new()
    {
        { "Dean", true },
        { "ViceDean", false },
        { "DepartmentHead", false },
        { "Lecturer", false },
        { "Secretary", false },
        { "Admin", true },
    };

    public static TheoryData<string, string> WriteAccess
    {
        get
        {
            var cases = new TheoryData<string, string>();
            foreach (var row in ReadAccess)
                foreach (var operation in Writes) cases.Add(row.Data.Item1, operation);
            return cases;
        }
    }

    [Theory]
    [MemberData(nameof(ReadAccess))]
    public async Task Lists_enforce_role_permissions(string role, bool allowed)
    {
        foreach (var path in new[] { "faculties", "departments", "users" })
        {
            using var response = await database.BrowserFor(role).GetAsync($"{Api}/{path}", Cancel);

            Assert.Equal(allowed ? HttpStatusCode.OK : HttpStatusCode.Forbidden, response.StatusCode);
            Assert.True(response.Headers.CacheControl?.NoStore);
        }
    }

    [Theory]
    [MemberData(nameof(WriteAccess))]
    public async Task Only_an_admin_blocks_people_and_grants_or_revokes_roles(string role, string operation)
    {
        using var request = await PrepareWriteAsync(operation, includeHeader: true);
        using var response = await database.BrowserFor(role).SendAsync(request, Cancel);

        Assert.Equal(role == "Admin" ? HttpStatusCode.NoContent : HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Theory]
    [InlineData("Admin", "training", HttpStatusCode.NoContent)]
    [InlineData("Admin", "research", HttpStatusCode.NoContent)]
    [InlineData("Admin", "facilities", HttpStatusCode.NoContent)]
    [InlineData("Admin", "other", HttpStatusCode.BadRequest)]
    [InlineData("Dean", "facilities", HttpStatusCode.Forbidden)]
    public async Task Only_an_admin_gives_a_vice_dean_one_of_the_three_portfolios(string role, string portfolio, HttpStatusCode expected)
    {
        var userId = await database.CreateAccountAsync(UniqueName(), "Lecturer");
        using var request = DatabaseFixture.CreateWriteRequest(HttpMethod.Post, $"{Api}/users/{userId}/assignments",
            new { facultyId = database.OwnFaculty, role = "ViceDean", portfolio });
        using var response = await database.BrowserFor(role).SendAsync(request, Cancel);

        Assert.Equal(expected, response.StatusCode);
    }

    [Fact]
    public async Task An_admin_does_not_grant_to_themself()
    {
        var own = (await database.Admin.GetFromJsonAsync<JsonElement>($"{Api}/auth/me", Cancel)).GetProperty("id").GetGuid();
        Assert.Equal(HttpStatusCode.Forbidden, await DatabaseFixture.WriteAsync(database.Admin, HttpMethod.Post, $"{Api}/users/{own}/assignments",
            new { role = "Dean", facultyId = database.OwnFaculty }));
    }

    [Theory]
    [InlineData("block user")]
    [InlineData("grant assignment")]
    [InlineData("revoke assignment")]
    public async Task Writes_require_the_app_header(string operation)
    {
        using var request = await PrepareWriteAsync(operation, includeHeader: false);
        using var response = await database.Admin.SendAsync(request, Cancel);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Theory]
    [InlineData("Dean", false)]
    [InlineData("Admin", true)]
    public async Task Lists_limit_faculties_and_users_to_the_allowed_scope(string role, bool seesOtherFaculty)
    {
        var marker = UniqueName();
        var ownAccount = await database.CreateAccountAsync($"{marker}-own", "Lecturer");
        var otherAccount = await database.CreateAccountAsync($"{marker}-other", "Lecturer", database.OtherFaculty);

        var browser = database.BrowserFor(role);
        var faculties = (await browser.GetFromJsonAsync<JsonElement>($"{Api}/faculties", Cancel))
            .EnumerateArray().Select(item => item.GetProperty("id").GetGuid()).ToArray();
        var accounts = (await DatabaseFixture.FindUsersAsync(browser, marker)).Select(item => item.GetProperty("id").GetGuid()).ToArray();
        Assert.Contains(database.OwnFaculty, faculties);
        Assert.Contains(ownAccount, accounts);
        Assert.Equal(seesOtherFaculty, faculties.Contains(database.OtherFaculty));
        Assert.Equal(seesOtherFaculty, accounts.Contains(otherAccount));
    }

    private async Task<HttpRequestMessage> PrepareWriteAsync(string operation, bool includeHeader)
    {
        switch (operation)
        {
            case "block user":
                var blocked = await database.CreateAccountAsync(UniqueName(), "Lecturer");
                return DatabaseFixture.CreateWriteRequest(HttpMethod.Patch, $"{Api}/users/{blocked}/status",
                    new { status = "BLOCKED" }, includeHeader);
            case "grant assignment":
                var userId = await database.CreateAccountAsync(UniqueName(), "Lecturer");
                return DatabaseFixture.CreateWriteRequest(HttpMethod.Post, $"{Api}/users/{userId}/assignments",
                    new { facultyId = database.OwnFaculty, role = "Secretary" }, includeHeader);
            case "revoke assignment":
                var assignment = await CreateLecturerAssignmentAsync();
                return DatabaseFixture.CreateWriteRequest(HttpMethod.Delete, $"{Api}/assignments/{assignment}", null, includeHeader);
            default:
                throw new ArgumentOutOfRangeException(nameof(operation), operation, null);
        }
    }

    private async Task<Guid> CreateLecturerAssignmentAsync()
    {
        var account = await database.CreateAccountAsync(UniqueName(), "Lecturer");
        var session = await Accounts.FindSessionAsync(account, null, Cancel);
        return session!.ActiveAssignment.Id;
    }

    private static string UniqueName() => $"test-{Guid.NewGuid():N}";
}
