using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using NpgsqlTypes;
using static Fms.Api.Tests.LecturerScenario;

namespace Fms.Api.Tests;

public sealed class LecturerListTests
{
    private readonly DatabaseFixture database;
    private readonly string marker = $"lecturers-{Guid.NewGuid():N}";
    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    public LecturerListTests(DatabaseFixture database)
    {
        Assert.SkipUnless(database.IsAvailable, "Set FMS_TEST_DB to run the lecturer list tests.");
        this.database = database;
    }

    [Theory]
    [InlineData("page=0")]
    [InlineData("page=x")]
    [InlineData("page=2147483648")]
    [InlineData("pageSize=0")]
    [InlineData("pageSize=101")]
    [InlineData("academicRank=TS")]
    [InlineData("academicRank=gs")]
    [InlineData("degree=GS")]
    [InlineData("degree=None")]
    [InlineData("facultyId=x")]
    [InlineData("departmentId=x")]
    [InlineData("search=%00")]
    public async Task Invalid_parameters_are_refused(string query)
    {
        using var response = await database.Admin.GetAsync($"{LecturersPath}?{query}", Cancel);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>(Cancel);
        Assert.Equal("Bộ lọc hoặc số trang không hợp lệ.", problem.GetProperty("detail").GetString());
    }

    [Theory]
    [InlineData(100, HttpStatusCode.OK)]
    [InlineData(101, HttpStatusCode.BadRequest)]
    public async Task Search_length_is_limited(int length, HttpStatusCode expected) =>
        Assert.Equal(expected, await GetStatusAsync(database.Admin, $"{LecturersPath}?search={new string('x', length)}"));

    [Fact]
    public async Task Pages_follow_the_order_and_count_each_person_once()
    {
        var expected = new List<Guid>();
        for (var number = 1; number <= 5; number++)
            expected.Add(await database.CreateAccountAsync($"{marker}-{number}", "Lecturer"));
        await database.AddAssignmentAsync(expected[0], "Dean");
        await database.AddAssignmentAsync(expected[0], "Lecturer", database.OtherFaculty);

        var seen = new List<Guid>();
        for (var number = 1; number <= 4; number++)
        {
            var page = await ReadPageAsync($"search={marker}&page={number}&pageSize=2");
            Assert.Equal((5, number, 2), (page.GetProperty("total").GetInt32(), page.GetProperty("page").GetInt32(),
                page.GetProperty("pageSize").GetInt32()));
            seen.AddRange(page.GetProperty("items").EnumerateArray().Select(item => item.GetProperty("id").GetGuid()));
        }
        Assert.Equal(expected, seen);

        var defaults = await ReadPageAsync("search=&academicRank=&degree=&facultyId=&departmentId=&page=&pageSize=");
        Assert.Equal((1, 20), (defaults.GetProperty("page").GetInt32(), defaults.GetProperty("pageSize").GetInt32()));
    }

    [Fact]
    public async Task People_with_the_same_name_are_ordered_by_id()
    {
        var ids = new List<Guid>();
        for (var number = 1; number <= 4; number++)
        {
            ids.Add(await database.CreateAccountAsync($"{marker}-{number}", "Lecturer"));
            await RenameAsync(ids[^1], marker);
        }
        var items = (await ReadPageAsync($"search={marker}")).GetProperty("items").EnumerateArray();
        Assert.Equal(ids.Order(), items.Select(item => item.GetProperty("id").GetGuid()));
    }

    [Fact]
    public async Task Search_covers_name_email_and_code_and_ignores_case()
    {
        var id = await database.CreateAccountAsync($"{marker}-code", "Lecturer", email: $"{marker}-mail@example.test");
        await RenameAsync(id, $"Đặng Ánh {marker}-name");
        foreach (var search in new[] { $"{marker}-CODE", $"{marker}-MAIL@", $"đặng ánh {marker}-NAME", $"  {marker}-code  " })
            Assert.Equal([$"{marker}-code"], await FindCodesAsync(search));
    }

    [Theory]
    [InlineData("%")]
    [InlineData("_")]
    [InlineData("\\")]
    [InlineData("'")]
    public async Task Special_characters_are_ordinary_in_a_search(string character)
    {
        await database.CreateAccountAsync($"{marker}{character}end", "Lecturer");
        await database.CreateAccountAsync($"{marker}-end", "Lecturer");
        Assert.Equal([$"{marker}{character}end"], await FindCodesAsync($"{marker}{character}end"));
        Assert.Empty(await FindCodesAsync($"{marker}{character}{character}"));
    }

    [Fact]
    public async Task Filters_match_titles_places_and_missing_values_and_combine()
    {
        await AddAsync("a", "GS", "TSKH", database.OwnDepartment);
        await AddAsync("b", null, "TS", database.OwnDepartment);
        await AddAsync("c", null, null, null);
        await database.CreateAccountAsync($"{marker}-d", "DepartmentHead", database.OtherFaculty, database.OtherDepartment);

        foreach (var (filters, expected) in new (string, string)[]
        {
            ("", "abcd"),
            ("&academicRank=GS", "a"),
            ("&academicRank=PGS", ""),
            ("&academicRank=none", "bcd"),
            ("&degree=TS", "b"),
            ("&degree=none", "cd"),
            ("&academicRank=none&degree=TS", "b"),
            ($"&facultyId={database.OwnFaculty}", "abc"),
            ($"&facultyId={database.OtherFaculty}", "d"),
            ($"&departmentId={database.OwnDepartment}", "ab"),
            ($"&departmentId={database.OtherDepartment}", "d"),
            ($"&departmentId={database.OwnDepartment}&degree=TSKH&facultyId={database.OwnFaculty}", "a"),
            ($"&departmentId={database.OwnDepartment}&facultyId={database.OtherFaculty}", ""),
        })
            Assert.Equal((filters, expected), (filters, string.Concat((await FindCodesAsync(marker, filters)).Select(code => code![^1]))));

        var first = (await ReadPageAsync($"search={marker}-a")).GetProperty("items")[0];
        Assert.Equal(("GS", "TSKH"), (first.GetProperty("academicRank").GetString(), first.GetProperty("degree").GetString()));
    }

    private async Task AddAsync(string suffix, string? rank, string? degree, Guid? department)
    {
        var id = await database.CreateAccountAsync($"{marker}-{suffix}", "Lecturer", membership: department);
        if (degree is not null)
        {
            await using var save = database.Source.CreateCommand(
                "INSERT INTO lecturer_profiles (user_id,academic_rank,degree) VALUES (@id,@rank,@degree)");
            save.Parameters.AddWithValue("id", id);
            save.Parameters.AddWithValue("rank", NpgsqlDbType.Text, (object?)rank ?? DBNull.Value);
            save.Parameters.AddWithValue("degree", NpgsqlDbType.Text, (object?)degree ?? DBNull.Value);
            await save.ExecuteNonQueryAsync(Cancel);
        }
    }

    private async Task RenameAsync(Guid id, string name)
    {
        await using var rename = database.Source.CreateCommand("UPDATE users SET full_name=@name WHERE id=@id");
        rename.Parameters.AddWithValue("name", name);
        rename.Parameters.AddWithValue("id", id);
        await rename.ExecuteNonQueryAsync(Cancel);
    }

    private Task<JsonElement> ReadPageAsync(string query) =>
        database.Admin.GetFromJsonAsync<JsonElement>($"{LecturersPath}?{query}", Cancel);

    private async Task<string?[]> FindCodesAsync(string search, string filters = "") =>
        [.. (await ReadPageAsync($"search={Uri.EscapeDataString(search)}{filters}")).GetProperty("items").EnumerateArray()
            .Select(item => item.GetProperty("staffCode").GetString())];
}
