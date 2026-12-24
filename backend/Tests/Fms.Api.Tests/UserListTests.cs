using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace Fms.Api.Tests;

public sealed class UserListTests
{
    private const string Users = "/api/v1/users";
    private readonly DatabaseFixture database;
    private readonly string marker = $"list-{Guid.NewGuid():N}";
    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    public UserListTests(DatabaseFixture database)
    {
        Assert.SkipUnless(database.IsAvailable, "Set FMS_TEST_DB to run the user list tests.");
        this.database = database;
    }

    [Theory]
    [InlineData("page=0")]
    [InlineData("page=-1")]
    [InlineData("page=x")]
    [InlineData("page=2147483648")]
    [InlineData("pageSize=0")]
    [InlineData("pageSize=101")]
    [InlineData("role=Owner")]
    [InlineData("role=admin")]
    [InlineData("status=active")]
    [InlineData("facultyId=x")]
    [InlineData("departmentId=x")]
    [InlineData("search=%00")]
    public async Task Invalid_parameters_are_refused_after_the_role_check(string query)
    {
        using var refused = await database.Admin.GetAsync($"{Users}?{query}", Cancel);
        Assert.Equal(HttpStatusCode.BadRequest, refused.StatusCode);
        var problem = await refused.Content.ReadFromJsonAsync<JsonElement>(Cancel);
        Assert.Equal("Bộ lọc hoặc số trang không hợp lệ.", problem.GetProperty("detail").GetString());
        using var forbidden = await database.BrowserFor("Lecturer").GetAsync($"{Users}?{query}", Cancel);
        Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);
    }

    [Theory]
    [InlineData(100, HttpStatusCode.OK)]
    [InlineData(101, HttpStatusCode.BadRequest)]
    public async Task Search_length_is_limited(int length, HttpStatusCode expected)
    {
        using var response = await database.Admin.GetAsync($"{Users}?search={new string('x', length)}", Cancel);
        Assert.Equal(expected, response.StatusCode);
    }

    [Fact]
    public async Task Pages_follow_the_order_and_report_the_total()
    {
        var expected = new List<Guid>();
        for (var number = 1; number <= 5; number++)
            expected.Add(await database.CreateAccountAsync($"{marker}-{number}", "Lecturer"));
        await database.AddAssignmentAsync(expected[0], "Secretary");

        var seen = new List<Guid>();
        for (var number = 1; number <= 3; number++)
        {
            var page = await ReadPageAsync($"search={marker}&page={number}&pageSize=2");
            Assert.Equal((5, number, 2), (page.GetProperty("total").GetInt32(), page.GetProperty("page").GetInt32(),
                page.GetProperty("pageSize").GetInt32()));
            seen.AddRange(page.GetProperty("items").EnumerateArray().Select(ReadId));
        }
        Assert.Equal(expected, seen);

        foreach (var number in new[] { 4, int.MaxValue })
        {
            var after = await ReadPageAsync($"search={marker}&page={number}&pageSize=2");
            Assert.Empty(after.GetProperty("items").EnumerateArray());
            Assert.Equal(5, after.GetProperty("total").GetInt32());
        }
        var defaults = await ReadPageAsync("search=&role=&status=&facultyId=&departmentId=&page=&pageSize=");
        Assert.Equal((1, 20), (defaults.GetProperty("page").GetInt32(), defaults.GetProperty("pageSize").GetInt32()));
    }

    [Fact]
    public async Task Search_covers_name_email_and_code_and_ignores_case()
    {
        var id = await database.CreateAccountAsync($"{marker}-code", "Lecturer", email: $"{marker}-mail@example.test");
        await using var rename = database.Source.CreateCommand("UPDATE users SET full_name=@name WHERE id=@id");
        rename.Parameters.AddWithValue("name", $"Đặng Ánh {marker}-name");
        rename.Parameters.AddWithValue("id", id);
        await rename.ExecuteNonQueryAsync(Cancel);

        foreach (var search in new[] { $"{marker}-CODE", $"{marker}-MAIL@", $"đặng ánh {marker}-NAME", $"  {marker}-code  " })
            Assert.Equal(id, ReadId(Assert.Single(await DatabaseFixture.FindUsersAsync(database.Admin, search))));
    }

    [Theory]
    [InlineData("%")]
    [InlineData("_")]
    [InlineData("\\")]
    [InlineData("'")]
    public async Task Special_characters_are_ordinary_in_a_search(string character)
    {
        var match = await database.CreateAccountAsync($"{marker}{character}end");
        await database.CreateAccountAsync($"{marker}-end");
        Assert.Equal(match, ReadId(Assert.Single(await DatabaseFixture.FindUsersAsync(database.Admin, $"{marker}{character}end"))));
        Assert.Empty(await DatabaseFixture.FindUsersAsync(database.Admin, $"{marker}{character}{character}"));
    }

    [Fact]
    public async Task Filters_follow_the_rules_of_the_screen_and_combine()
    {
        await AddPeopleAsync();
        var own = $"&facultyId={database.OwnFaculty}";
        var other = $"&facultyId={database.OtherFaculty}";
        var ownDepartment = $"&departmentId={database.OwnDepartment}";

        await AssertFoundAsync(database.Admin, "", "admin", "blocked", "dual", "head", "loose", "member", "other");
        await AssertFoundAsync(database.Admin, "&status=BLOCKED", "blocked");
        await AssertFoundAsync(database.Admin, "&status=ACTIVE&role=Lecturer", "dual", "other");
        await AssertFoundAsync(database.Admin, "&role=Admin", "admin");
        await AssertFoundAsync(database.Admin, "&role=Admin" + own);
        await AssertFoundAsync(database.Admin, "&role=Dean");
        await AssertFoundAsync(database.Admin, "&role=unassigned", "loose", "member");
        await AssertFoundAsync(database.Admin, "&role=unassigned" + own, "member");
        await AssertFoundAsync(database.Admin, "&role=unassigned" + other);
        await AssertFoundAsync(database.Admin, own, "blocked", "dual", "head", "member");
        await AssertFoundAsync(database.Admin, other, "dual", "other");
        // The person holds both the role and the faculty, but not in one assignment.
        await AssertFoundAsync(database.Admin, "&role=Lecturer" + own, "blocked");
        await AssertFoundAsync(database.Admin, "&role=Lecturer" + other, "dual", "other");
        await AssertFoundAsync(database.Admin, "&role=Secretary" + own, "dual");
        await AssertFoundAsync(database.Admin, ownDepartment, "head", "member");
        await AssertFoundAsync(database.Admin, ownDepartment + "&role=DepartmentHead" + own + "&status=ACTIVE", "head");
        await AssertFoundAsync(database.Admin, ownDepartment + other);
        await AssertFoundAsync(database.Admin, ownDepartment + "&status=BLOCKED");
    }

    [Fact]
    public async Task Dean_filters_do_not_reveal_assignments_of_other_faculties()
    {
        await AddPeopleAsync();
        var other = $"&facultyId={database.OtherFaculty}";

        await AssertFoundAsync(database.Dean, "", "blocked", "dual", "head", "loose", "member");
        await AssertFoundAsync(database.Dean, "&role=Lecturer", "blocked");
        await AssertFoundAsync(database.Dean, "&role=Secretary", "dual");
        await AssertFoundAsync(database.Dean, "&role=Admin");
        await AssertFoundAsync(database.Dean, other);
        await AssertFoundAsync(database.Dean, "&role=Lecturer" + other);
        await AssertFoundAsync(database.Dean, "&role=unassigned", "loose", "member");

        await database.CreateAccountAsync($"{marker}-visitor", "Lecturer", membership: database.OtherDepartment);
        await AssertFoundAsync(database.Admin, $"&departmentId={database.OtherDepartment}", "visitor");
        await AssertFoundAsync(database.Dean, $"&departmentId={database.OtherDepartment}");

        var dual = Assert.Single(await DatabaseFixture.FindUsersAsync(database.Dean, $"{marker}-dual"));
        Assert.True(dual.GetProperty("assignedElsewhere").GetBoolean());
        Assert.Equal("Secretary", Assert.Single(dual.GetProperty("assignments").EnumerateArray()).GetProperty("role").GetString());
    }

    private async Task AddPeopleAsync()
    {
        await database.CreateAccountAsync($"{marker}-admin", "Admin");
        var blocked = await database.CreateAccountAsync($"{marker}-blocked", "Lecturer");
        await using var block = database.Source.CreateCommand("UPDATE users SET status='BLOCKED' WHERE id=@id");
        block.Parameters.AddWithValue("id", blocked);
        await block.ExecuteNonQueryAsync(Cancel);
        var dual = await database.CreateAccountAsync($"{marker}-dual", "Lecturer", database.OtherFaculty);
        await database.AddAssignmentAsync(dual, "Secretary");
        await database.CreateAccountAsync($"{marker}-head", "DepartmentHead", department: database.OwnDepartment);
        await database.CreateAccountAsync($"{marker}-loose");
        await database.CreateAccountAsync($"{marker}-member", membership: database.OwnDepartment);
        await database.CreateAccountAsync($"{marker}-other", "Lecturer", database.OtherFaculty);
    }

    private async Task AssertFoundAsync(HttpClient browser, string filters, params string[] expected)
    {
        var found = await DatabaseFixture.FindUsersAsync(browser, marker, filters);
        Assert.Equal(expected, found.Select(user => user.GetProperty("staffCode").GetString()![(marker.Length + 1)..]));
    }

    private Task<JsonElement> ReadPageAsync(string query) =>
        database.Admin.GetFromJsonAsync<JsonElement>($"{Users}?{query}", Cancel);

    private static Guid ReadId(JsonElement user) => user.GetProperty("id").GetGuid();
}
