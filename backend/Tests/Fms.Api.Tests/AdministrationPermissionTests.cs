using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Fms.Accounts.Data;
using Fms.Faculties.Data;
using Microsoft.Extensions.DependencyInjection;

namespace Fms.Api.Tests;

public class AdministrationPermissionTests
{
    private const string Administration = "/api/v1/administration";
    private static readonly (string Operation, HttpStatusCode Status, bool SuperAdminOnly)[] Writes =
    [
        ("create faculty", HttpStatusCode.OK, true),
        ("update faculty", HttpStatusCode.OK, true),
        ("delete faculty", HttpStatusCode.NoContent, true),
        ("create account", HttpStatusCode.OK, false),
        ("grant assignment", HttpStatusCode.NoContent, false),
        ("revoke assignment", HttpStatusCode.NoContent, false),
    ];
    private readonly DatabaseFixture database;
    private AccountStore Accounts => database.Services.GetRequiredService<AccountStore>();
    private FacultyStore Faculties => database.Services.GetRequiredService<FacultyStore>();
    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    public AdministrationPermissionTests(DatabaseFixture database)
    {
        Assert.SkipUnless(database.IsAvailable, "Set FMS_TEST_DB to run the permission tests.");
        this.database = database;
    }

    public static TheoryData<string, bool> OverviewAccess => new()
    {
        { "Dean", true },
        { "ViceDean", false },
        { "DepartmentHead", false },
        { "Lecturer", false },
        { "Secretary", false },
        { "Admin", false },
        { "SuperAdmin", true },
    };

    public static TheoryData<string, string, HttpStatusCode> WriteAccess
    {
        get
        {
            var cases = new TheoryData<string, string, HttpStatusCode>();
            foreach (var row in OverviewAccess)
                foreach (var (operation, status, superAdminOnly) in Writes)
                {
                    var (role, canManageAccounts) = row.Data;
                    var allowed = superAdminOnly ? role == "SuperAdmin" : canManageAccounts;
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
            foreach (var (operation, _, superAdminOnly) in Writes)
                cases.Add(superAdminOnly ? "SuperAdmin" : "Dean", operation);
            return cases;
        }
    }

    [Theory]
    [MemberData(nameof(OverviewAccess))]
    public async Task Overview_enforces_role_permissions(string role, bool allowed)
    {
        using var response = await database.BrowserFor(role).GetAsync($"{Administration}/overview", Cancel);

        Assert.Equal(allowed ? HttpStatusCode.OK : HttpStatusCode.Forbidden, response.StatusCode);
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
    [InlineData("SuperAdmin", true)]
    public async Task Overview_limits_faculties_and_accounts_to_the_allowed_scope(string role, bool seesOtherFaculty)
    {
        var ownAccount = await database.CreateAccountAsync(UniqueName(), "Lecturer");
        var otherAccount = await database.CreateAccountAsync(UniqueName(), "Lecturer", database.OtherFaculty);

        var overview = await database.BrowserFor(role).GetFromJsonAsync<JsonElement>($"{Administration}/overview", Cancel);

        var faculties = overview.GetProperty("faculties").EnumerateArray().Select(item => item.GetProperty("id").GetGuid()).ToArray();
        var accounts = overview.GetProperty("accounts").EnumerateArray().Select(item => item.GetProperty("id").GetGuid()).ToArray();
        Assert.Contains(database.OwnFaculty, faculties);
        Assert.Contains(ownAccount, accounts);
        Assert.Equal(seesOtherFaculty, faculties.Contains(database.OtherFaculty));
        Assert.Equal(seesOtherFaculty, accounts.Contains(otherAccount));
    }

    [Fact]
    public async Task Dean_cannot_create_an_account_in_another_faculty()
    {
        using var request = DatabaseFixture.CreateWriteRequest(HttpMethod.Post, $"{Administration}/accounts",
            LecturerAccount(database.OtherFaculty));
        using var response = await database.Dean.SendAsync(request, Cancel);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Dean_cannot_revoke_an_assignment_in_another_faculty()
    {
        var assignment = await CreateLecturerAssignmentAsync(database.OtherFaculty);
        using var request = DatabaseFixture.CreateWriteRequest(HttpMethod.Delete, $"{Administration}/assignments/{assignment}", null);
        using var response = await database.Dean.SendAsync(request, Cancel);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    private async Task<HttpRequestMessage> PrepareWriteAsync(string operation, bool includeHeader)
    {
        switch (operation)
        {
            case "create faculty":
                return DatabaseFixture.CreateWriteRequest(HttpMethod.Post, $"{Administration}/faculties",
                    new { name = UniqueName() }, includeHeader);
            case "update faculty":
                var update = await Faculties.SaveFacultyAsync(null, UniqueName(), Cancel);
                return DatabaseFixture.CreateWriteRequest(HttpMethod.Put, $"{Administration}/faculties/{update!.Id}",
                    new { name = UniqueName() }, includeHeader);
            case "delete faculty":
                var delete = await Faculties.SaveFacultyAsync(null, UniqueName(), Cancel);
                return DatabaseFixture.CreateWriteRequest(HttpMethod.Delete, $"{Administration}/faculties/{delete!.Id}", null, includeHeader);
            case "create account":
                return DatabaseFixture.CreateWriteRequest(HttpMethod.Post, $"{Administration}/accounts",
                    LecturerAccount(database.OwnFaculty), includeHeader);
            case "grant assignment":
                var login = UniqueName();
                await database.CreateAccountAsync(login, "Lecturer");
                return DatabaseFixture.CreateWriteRequest(HttpMethod.Post, $"{Administration}/assignments",
                    new { login, facultyId = database.OwnFaculty, role = "Secretary" }, includeHeader);
            case "revoke assignment":
                var assignment = await CreateLecturerAssignmentAsync(database.OwnFaculty);
                return DatabaseFixture.CreateWriteRequest(HttpMethod.Delete, $"{Administration}/assignments/{assignment}", null, includeHeader);
            default:
                throw new ArgumentOutOfRangeException(nameof(operation), operation, null);
        }
    }

    private async Task<Guid> CreateLecturerAssignmentAsync(Guid facultyId)
    {
        var account = await database.CreateAccountAsync(UniqueName(), "Lecturer", facultyId);
        var session = await Accounts.FindSessionAsync(account, null, Cancel);
        return session!.Active!.Id;
    }

    private static object LecturerAccount(Guid facultyId)
    {
        var username = UniqueName();
        return new { username, name = username, password = $"test-{Guid.NewGuid():N}", facultyId, role = "Lecturer" };
    }

    private static string UniqueName() => $"test-{Guid.NewGuid():N}";
}
