using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using static Fms.Api.Tests.LecturerScenario;

namespace Fms.Api.Tests;

public sealed class LecturerPermissionTests
{
    private readonly DatabaseFixture database;
    private readonly string marker = $"access-{Guid.NewGuid():N}";
    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    public LecturerPermissionTests(DatabaseFixture database)
    {
        Assert.SkipUnless(database.IsAvailable, "Set FMS_TEST_DB to run the lecturer permission tests.");
        this.database = database;
    }

    public enum Place { OwnDepartment, OwnFaculty, OtherFaculty }

    [Theory]
    [InlineData("Admin", Place.OwnDepartment, 200, 204, 204)]
    [InlineData("Admin", Place.OwnFaculty, 200, 204, 204)]
    [InlineData("Admin", Place.OtherFaculty, 200, 204, 204)]
    [InlineData("Secretary", Place.OwnDepartment, 200, 204, 204)]
    [InlineData("Secretary", Place.OwnFaculty, 200, 204, 204)]
    [InlineData("Secretary", Place.OtherFaculty, 404, 404, 404)]
    [InlineData("Dean", Place.OwnFaculty, 200, 403, 403)]
    [InlineData("Dean", Place.OtherFaculty, 404, 404, 404)]
    [InlineData("ViceDean", Place.OwnFaculty, 200, 403, 403)]
    [InlineData("ViceDean", Place.OtherFaculty, 404, 404, 404)]
    [InlineData("DepartmentHead", Place.OwnDepartment, 200, 403, 403)]
    [InlineData("DepartmentHead", Place.OwnFaculty, 404, 404, 404)]
    [InlineData("DepartmentHead", Place.OtherFaculty, 404, 404, 404)]
    [InlineData("Lecturer", Place.OwnDepartment, 404, 404, 404)]
    [InlineData("Lecturer", Place.OwnFaculty, 404, 404, 404)]
    [InlineData("Lecturer", Place.OtherFaculty, 404, 404, 404)]
    public async Task Each_role_is_allowed_or_refused_on_every_path(string role, Place place, int read, int titles, int change)
    {
        var target = place switch
        {
            Place.OwnDepartment => await database.CreateAccountAsync(marker, "Lecturer", membership: database.OwnDepartment),
            Place.OwnFaculty => await database.CreateAccountAsync(marker, "Lecturer"),
            _ => await database.CreateAccountAsync(marker, "Lecturer", database.OtherFaculty, membership: database.OtherDepartment),
        };
        var qualification = await AddQualificationAsync(database.Admin, target, Qualification());
        var browser = database.BrowserFor(role);
        var path = $"{LecturersPath}/{target}";

        Assert.Equal(read, (int)await GetStatusAsync(browser, path));
        if (read == 200)
        {
            var profile = await ReadAsync(browser, target);
            Assert.Equal((change == 204, titles == 204),
                (profile.GetProperty("canEdit").GetBoolean(), profile.GetProperty("canEditTitles").GetBoolean()));
        }

        var saved = change == 204 ? 200 : change;
        var results = new List<int>();
        foreach (var (method, suffix, body) in new (HttpMethod, string, object?)[]
        {
            (HttpMethod.Put, "titles", new { academicRank = "PGS", degree = "TS" }),
            (HttpMethod.Put, "research", new { researchInterests = "Dữ liệu" }),
            (HttpMethod.Post, "qualifications", Qualification("Thạc sĩ")),
            (HttpMethod.Put, $"qualifications/{qualification}", Qualification("Cử nhân")),
            (HttpMethod.Delete, $"qualifications/{qualification}", null),
        })
            results.Add((int)(await WriteAsync(browser, method, $"{path}/{suffix}", body)).Status);
        Assert.Equal([titles, change, saved, saved, change], results);

        if (change == 204) return;
        var unchanged = await ReadAsync(database.Admin, target);
        Assert.Equal((null, null, null), (unchanged.GetProperty("academicRank").GetString(),
            unchanged.GetProperty("degree").GetString(), unchanged.GetProperty("researchInterests").GetString()));
        Assert.Equal("Tiến sĩ", Assert.Single(unchanged.GetProperty("qualifications").EnumerateArray()).GetProperty("title").GetString());
        Assert.Empty(await database.ReadHistoryAsync(target));
        Assert.Single(await database.ReadHistoryAsync(qualification));
    }

    [Theory]
    [InlineData("Dean")]
    [InlineData("ViceDean")]
    [InlineData("DepartmentHead")]
    [InlineData("Lecturer")]
    public async Task Academic_people_change_their_own_profile_but_not_their_titles(string role)
    {
        var id = await database.CreateAccountAsync(marker, role, department: role == "DepartmentHead" ? database.OwnDepartment : null,
            portfolio: role == "ViceDean" ? "research" : null);
        using var browser = database.SignIn(id);
        await AssertOwnProfileAsync(browser, id, canEditTitles: false);
    }

    [Fact]
    public async Task A_secretary_who_is_also_a_lecturer_manages_the_faculty_and_their_own_profile()
    {
        var id = await database.CreateAccountAsync(marker, "Lecturer");
        var secretary = await database.AddAssignmentAsync(id, "Secretary");
        using var browser = database.SignIn(id);
        await AssertOwnProfileAsync(browser, id, canEditTitles: false);
        Assert.Equal(HttpStatusCode.Forbidden, await GetStatusAsync(browser, LecturersPath));

        await SwitchAsync(browser, secretary);
        await AssertOwnProfileAsync(browser, id, canEditTitles: true);
        Assert.Equal(HttpStatusCode.OK, await GetStatusAsync(browser, LecturersPath));
    }

    [Fact]
    public async Task A_secretary_who_teaches_elsewhere_keeps_their_own_profile_without_its_titles()
    {
        var id = await database.CreateAccountAsync(marker, "Lecturer", database.OtherFaculty);
        var secretary = await database.AddAssignmentAsync(id, "Secretary");
        using var browser = database.SignIn(id);
        await SwitchAsync(browser, secretary);

        await AssertOwnProfileAsync(browser, id, canEditTitles: false);
        Assert.Empty(await FindCodesAsync(browser));
    }

    [Theory]
    [InlineData("Secretary")]
    [InlineData("Admin")]
    [InlineData(null)]
    public async Task People_without_an_academic_role_are_not_lecturers(string? role)
    {
        var id = await database.CreateAccountAsync(marker, role, membership: database.OwnDepartment);
        foreach (var viewer in new[] { "Admin", "Secretary", "Dean", "DepartmentHead" })
            Assert.Equal(HttpStatusCode.NotFound, await GetStatusAsync(database.BrowserFor(viewer), $"{LecturersPath}/{id}"));
        Assert.Empty(await FindCodesAsync(database.Admin));
        var (status, detail) = await WriteAsync(database.Admin, HttpMethod.Put, $"{LecturersPath}/{id}/titles", new { degree = "TS" });
        Assert.Equal((HttpStatusCode.NotFound, "Không tìm thấy giảng viên."), (status, detail));
        if (role is null) return;

        using var browser = database.SignIn(id);
        Assert.Equal(HttpStatusCode.NotFound, await GetStatusAsync(browser, $"{LecturersPath}/{id}"));
        Assert.Equal(HttpStatusCode.NotFound,
            (await WriteAsync(browser, HttpMethod.Put, $"{LecturersPath}/{id}/research", new { researchInterests = "x" })).Status);
    }

    [Fact]
    public async Task Unknown_people_outsiders_and_non_lecturers_get_the_same_answer()
    {
        var outsider = await database.CreateAccountAsync($"{marker}-out", "Lecturer", database.OtherFaculty);
        foreach (var id in new[] { outsider, database.UserFor("Secretary"), Guid.NewGuid() })
        {
            using var response = await database.Dean.GetAsync($"{LecturersPath}/{id}", Cancel);
            Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
            var problem = await response.Content.ReadFromJsonAsync<JsonElement>(Cancel);
            Assert.Equal("Không tìm thấy giảng viên.", problem.GetProperty("detail").GetString());
        }
    }

    [Fact]
    public async Task Roles_in_another_faculty_are_only_visible_to_admins_and_the_person()
    {
        var id = await database.CreateAccountAsync(marker, "Lecturer", membership: database.OtherDepartment);
        await database.AddAssignmentAsync(id, "DepartmentHead", database.OtherFaculty, database.OtherDepartment);
        await database.AddAssignmentAsync(id, "Secretary");

        foreach (var viewer in new[] { "Dean", "ViceDean", "Secretary" })
        {
            var browser = database.BrowserFor(viewer);
            var listed = Assert.Single(await FindAsync(browser));
            foreach (var seen in new[] { listed, await ReadAsync(browser, id) })
            {
                Assert.Equal([await ReadNameAsync("faculties", database.OwnFaculty)], ReadTexts(seen, "faculties"));
                Assert.Equal(["Lecturer"], ReadTexts(seen, "roles"));
                Assert.Empty(ReadTexts(seen, "departments"));
            }
            Assert.Empty(await FindAsync(browser, $"&facultyId={database.OtherFaculty}"));
            Assert.Empty(await FindAsync(browser, $"&departmentId={database.OtherDepartment}"));
            Assert.Single(await FindAsync(browser, $"&facultyId={database.OwnFaculty}"));
        }

        using var self = database.SignIn(id);
        foreach (var seen in new[] { Assert.Single(await FindAsync(database.Admin)), await ReadAsync(self, id) })
        {
            Assert.Equal(2, ReadTexts(seen, "faculties").Length);
            Assert.Equal(["DepartmentHead", "Lecturer"], ReadTexts(seen, "roles"));
            Assert.Equal([await ReadNameAsync("departments", database.OtherDepartment)], ReadTexts(seen, "departments"));
        }
        Assert.Single(await FindAsync(database.Admin, $"&facultyId={database.OtherFaculty}&departmentId={database.OtherDepartment}"));
    }

    [Fact]
    public async Task A_department_head_sees_members_and_heads_of_the_department_only()
    {
        var sibling = await database.CreateDepartmentAsync(database.OwnFaculty);
        await database.CreateAccountAsync($"{marker}-member", "Lecturer", membership: database.OwnDepartment);
        var headId = await database.CreateAccountAsync($"{marker}-head", "DepartmentHead", department: database.OwnDepartment, membership: sibling);
        await database.CreateAccountAsync($"{marker}-sibling", "Lecturer", membership: sibling);
        await database.CreateAccountAsync($"{marker}-loose", "Lecturer");
        await database.CreateAccountAsync($"{marker}-visitor", "Lecturer", database.OtherFaculty, membership: database.OwnDepartment);
        await database.CreateAccountAsync($"{marker}-clerk", "Secretary", membership: database.OwnDepartment);
        var head = database.BrowserFor("DepartmentHead");

        Assert.Equal([$"{marker}-head", $"{marker}-member"], await FindCodesAsync(head));
        Assert.Equal(new[] { await ReadNameAsync("departments", database.OwnDepartment), await ReadNameAsync("departments", sibling) }.Order(),
            ReadTexts(await ReadAsync(head, headId), "departments").Order());
        Assert.Equal([$"{marker}-head", $"{marker}-member"], await FindCodesAsync(head, $"&departmentId={database.OwnDepartment}"));
        Assert.Equal([$"{marker}-head"], await FindCodesAsync(head, $"&departmentId={sibling}"));
        Assert.Empty(await FindCodesAsync(head, $"&departmentId={database.OtherDepartment}"));
        Assert.Empty(await FindCodesAsync(head, $"&facultyId={database.OtherFaculty}"));
        Assert.Equal([$"{marker}-head", $"{marker}-loose", $"{marker}-member", $"{marker}-sibling"], await FindCodesAsync(database.Dean));
    }

    [Theory]
    [InlineData("Admin", true)]
    [InlineData("Secretary", true)]
    [InlineData("Dean", true)]
    [InlineData("ViceDean", true)]
    [InlineData("DepartmentHead", true)]
    [InlineData("Lecturer", false)]
    public async Task Lists_are_open_to_every_role_except_lecturers(string role, bool allowed)
    {
        var browser = database.BrowserFor(role);
        var expected = allowed ? HttpStatusCode.OK : HttpStatusCode.Forbidden;
        Assert.Equal(expected, await GetStatusAsync(browser, LecturersPath));
        Assert.Equal(expected, await GetStatusAsync(browser, $"{LecturersPath}/departments"));
        Assert.Equal(allowed ? HttpStatusCode.BadRequest : HttpStatusCode.Forbidden, await GetStatusAsync(browser, $"{LecturersPath}?page=0"));
    }

    [Fact]
    public async Task Department_options_follow_the_scope_and_the_order()
    {
        var sibling = await database.CreateDepartmentAsync(database.OwnFaculty);
        foreach (var role in new[] { "Dean", "ViceDean", "Secretary" })
        {
            var options = await ReadDepartmentsAsync(role);
            Assert.All(options, option => Assert.Equal(database.OwnFaculty, option.GetProperty("facultyId").GetGuid()));
            Assert.Contains(options, option => option.GetProperty("id").GetGuid() == sibling);
            Assert.Contains(options, option => option.GetProperty("id").GetGuid() == database.OwnDepartment);
        }

        var own = Assert.Single(await ReadDepartmentsAsync("DepartmentHead"));
        Assert.Equal(database.OwnDepartment, own.GetProperty("id").GetGuid());
        Assert.Equal(await ReadNameAsync("departments", database.OwnDepartment), own.GetProperty("name").GetString());
        Assert.Equal(await ReadNameAsync("faculties", database.OwnFaculty), own.GetProperty("facultyName").GetString());

        var all = (await ReadDepartmentsAsync("Admin")).Select(option => option.GetProperty("id").GetGuid()).ToList();
        Assert.Contains(database.OwnDepartment, all);
        Assert.Contains(database.OtherDepartment, all);
        Assert.True(all.IndexOf(database.OwnDepartment) < all.IndexOf(database.OtherDepartment));
    }

    [Fact]
    public async Task Department_options_list_the_whole_faculty_by_name()
    {
        // Other tests add departments to the shared faculties while this one runs.
        var faculty = await database.CreateFacultyAsync();
        for (var count = 0; count < 5; count++) await database.CreateDepartmentAsync(faculty);
        using var dean = database.SignIn(await database.CreateAccountAsync(marker, "Dean", faculty));

        var options = await ReadDepartmentsAsync(dean);

        Assert.Equal(await database.ReadAsync<Guid[]>(
            "SELECT array_agg(id ORDER BY name) FROM departments WHERE faculty_id=@id", faculty),
            options.Select(option => option.GetProperty("id").GetGuid()));
    }

    [Fact]
    public async Task Changes_without_the_app_header_are_refused()
    {
        var target = await database.CreateAccountAsync(marker, "Lecturer");
        var qualification = await AddQualificationAsync(database.Admin, target, Qualification());
        foreach (var (method, suffix, body) in new (HttpMethod, string, object?)[]
        {
            (HttpMethod.Put, "titles", new { degree = "TS" }),
            (HttpMethod.Put, "research", new { researchInterests = "x" }),
            (HttpMethod.Post, "qualifications", Qualification("Thạc sĩ")),
            (HttpMethod.Put, $"qualifications/{qualification}", Qualification("Thạc sĩ")),
            (HttpMethod.Delete, $"qualifications/{qualification}", null),
        })
        {
            var (status, detail) = await WriteAsync(database.Admin, method, $"{LecturersPath}/{target}/{suffix}", body, includeHeader: false);
            Assert.Equal((HttpStatusCode.BadRequest, "Yêu cầu không hợp lệ. Hãy tải lại trang và thử lại."), (status, detail));
        }
        Assert.Empty(await database.ReadHistoryAsync(target));
        Assert.Single(await database.ReadHistoryAsync(qualification));
    }

    private static async Task AssertOwnProfileAsync(HttpClient browser, Guid id, bool canEditTitles)
    {
        var path = $"{LecturersPath}/{id}";
        var profile = await ReadAsync(browser, id);
        Assert.Equal((true, canEditTitles),
            (profile.GetProperty("canEdit").GetBoolean(), profile.GetProperty("canEditTitles").GetBoolean()));
        Assert.Equal(canEditTitles ? HttpStatusCode.NoContent : HttpStatusCode.Forbidden,
            (await WriteAsync(browser, HttpMethod.Put, $"{path}/titles", new { degree = "TS" })).Status);
        Assert.Equal(HttpStatusCode.NoContent,
            (await WriteAsync(browser, HttpMethod.Put, $"{path}/research", new { researchInterests = "Dữ liệu" })).Status);
        var qualification = await AddQualificationAsync(browser, id, Qualification());
        Assert.Equal(HttpStatusCode.OK,
            (await WriteAsync(browser, HttpMethod.Put, $"{path}/qualifications/{qualification}", Qualification("Thạc sĩ"))).Status);
        Assert.Equal(HttpStatusCode.NoContent,
            (await WriteAsync(browser, HttpMethod.Delete, $"{path}/qualifications/{qualification}")).Status);
    }

    private Task<JsonElement[]> ReadDepartmentsAsync(string role) => ReadDepartmentsAsync(database.BrowserFor(role));

    private static async Task<JsonElement[]> ReadDepartmentsAsync(HttpClient browser) =>
        [.. (await browser.GetFromJsonAsync<JsonElement>($"{LecturersPath}/departments", Cancel)).EnumerateArray()];

    private async Task<JsonElement[]> FindAsync(HttpClient browser, string filters = "") =>
        [.. (await browser.GetFromJsonAsync<JsonElement>($"{LecturersPath}?search={marker}{filters}", Cancel)).GetProperty("items").EnumerateArray()];

    private async Task<string?[]> FindCodesAsync(HttpClient browser, string filters = "") =>
        [.. (await FindAsync(browser, filters)).Select(item => item.GetProperty("staffCode").GetString())];

    private Task<string> ReadNameAsync(string table, Guid id) =>
        database.ReadAsync<string>($"SELECT name FROM {table} WHERE id=@id", id);
}
