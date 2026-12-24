using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Fms.Accounts.Data;
using Microsoft.Extensions.DependencyInjection;

namespace Fms.Api.Tests;

public class AdministrationPermissionTests
{
    private const string Api = "/api/v1";
    private static readonly (string Operation, HttpStatusCode Status, bool AdminOnly)[] Writes =
    [
        ("create faculty", HttpStatusCode.OK, true),
        ("update faculty", HttpStatusCode.OK, true),
        ("delete faculty", HttpStatusCode.NoContent, true),
        ("create department", HttpStatusCode.OK, false),
        ("update department", HttpStatusCode.OK, false),
        ("delete department", HttpStatusCode.NoContent, false),
        ("block user", HttpStatusCode.NoContent, true),
        ("grant assignment", HttpStatusCode.NoContent, false),
        ("revoke assignment", HttpStatusCode.NoContent, false),
    ];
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

    public static TheoryData<string, string, HttpStatusCode> WriteAccess
    {
        get
        {
            var cases = new TheoryData<string, string, HttpStatusCode>();
            foreach (var row in ReadAccess)
                foreach (var (operation, status, adminOnly) in Writes)
                {
                    var (role, canManageAccounts) = row.Data;
                    var allowed = adminOnly ? role == "Admin" : canManageAccounts;
                    cases.Add(role, operation, allowed ? status : HttpStatusCode.Forbidden);
                }
            return cases;
        }
    }

    public static TheoryData<string, string> WritesWithoutHeader
    {
        get
        {
            var cases = new TheoryData<string, string>();
            foreach (var (operation, _, adminOnly) in Writes)
                cases.Add(adminOnly ? "Admin" : "Dean", operation);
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
    public async Task Writes_enforce_role_permissions(string role, string operation, HttpStatusCode expected)
    {
        using var request = await PrepareWriteAsync(operation, includeHeader: true);
        using var response = await database.BrowserFor(role).SendAsync(request, Cancel);

        Assert.Equal(expected, response.StatusCode);
    }

    [Theory]
    [MemberData(nameof(WritesWithoutHeader))]
    public async Task Writes_require_the_app_header(string role, string operation)
    {
        using var request = await PrepareWriteAsync(operation, includeHeader: false);
        using var response = await database.BrowserFor(role).SendAsync(request, Cancel);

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

    [Fact]
    public async Task Dean_cannot_revoke_an_assignment_in_another_faculty()
    {
        var assignment = await CreateLecturerAssignmentAsync(database.OtherFaculty);
        using var request = DatabaseFixture.CreateWriteRequest(HttpMethod.Delete, $"{Api}/assignments/{assignment}", null);
        using var response = await database.Dean.SendAsync(request, Cancel);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    private async Task<HttpRequestMessage> PrepareWriteAsync(string operation, bool includeHeader)
    {
        switch (operation)
        {
            case "create faculty":
                return DatabaseFixture.CreateWriteRequest(HttpMethod.Post, $"{Api}/faculties",
                    new { name = UniqueName() }, includeHeader);
            case "update faculty":
                var update = await database.CreateFacultyAsync();
                return DatabaseFixture.CreateWriteRequest(HttpMethod.Put, $"{Api}/faculties/{update}",
                    new { name = UniqueName() }, includeHeader);
            case "delete faculty":
                var delete = await database.CreateFacultyAsync();
                return DatabaseFixture.CreateWriteRequest(HttpMethod.Delete, $"{Api}/faculties/{delete}", null, includeHeader);
            case "create department":
                return DatabaseFixture.CreateWriteRequest(HttpMethod.Post, $"{Api}/departments",
                    new { facultyId = database.OwnFaculty, name = UniqueName() }, includeHeader);
            case "update department":
                var renamed = await database.CreateDepartmentAsync(database.OwnFaculty);
                return DatabaseFixture.CreateWriteRequest(HttpMethod.Put, $"{Api}/departments/{renamed}",
                    new { name = UniqueName() }, includeHeader);
            case "delete department":
                var removed = await database.CreateDepartmentAsync(database.OwnFaculty);
                return DatabaseFixture.CreateWriteRequest(HttpMethod.Delete, $"{Api}/departments/{removed}", null, includeHeader);
            case "block user":
                var blocked = await database.CreateAccountAsync(UniqueName(), "Lecturer");
                return DatabaseFixture.CreateWriteRequest(HttpMethod.Patch, $"{Api}/users/{blocked}/status",
                    new { status = "BLOCKED" }, includeHeader);
            case "grant assignment":
                var userId = await database.CreateAccountAsync(UniqueName(), "Lecturer");
                return DatabaseFixture.CreateWriteRequest(HttpMethod.Post, $"{Api}/users/{userId}/assignments",
                    new { facultyId = database.OwnFaculty, role = "Secretary" }, includeHeader);
            case "revoke assignment":
                var assignment = await CreateLecturerAssignmentAsync(database.OwnFaculty);
                return DatabaseFixture.CreateWriteRequest(HttpMethod.Delete, $"{Api}/assignments/{assignment}", null, includeHeader);
            default:
                throw new ArgumentOutOfRangeException(nameof(operation), operation, null);
        }
    }

    private async Task<Guid> CreateLecturerAssignmentAsync(Guid facultyId)
    {
        var account = await database.CreateAccountAsync(UniqueName(), "Lecturer", facultyId);
        var session = await Accounts.FindSessionAsync(account, null, Cancel);
        return session!.ActiveAssignment.Id;
    }

    private static string UniqueName() => $"test-{Guid.NewGuid():N}";
}
