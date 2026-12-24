using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Fms.Testing;
using static Fms.Api.Tests.LecturerScenario;

namespace Fms.Api.Tests;

public sealed class LecturerProfileTests
{
    private readonly DatabaseFixture database;
    private static CancellationToken Cancel => TestContext.Current.CancellationToken;
    private static int CurrentYear => DateTimeOffset.UtcNow.ToOffset(TimeSpan.FromHours(7)).Year;

    public LecturerProfileTests(DatabaseFixture database)
    {
        Assert.SkipUnless(database.IsAvailable, "Set FMS_TEST_DB to run the lecturer profile tests.");
        this.database = database;
    }

    [Fact]
    public async Task A_person_without_a_profile_row_has_empty_values()
    {
        var id = await CreateLecturerAsync();
        var profile = await ReadAsync(database.Admin, id);
        foreach (var property in new[] { "academicRank", "degree", "researchInterests", "email" })
            Assert.Equal(JsonValueKind.Null, profile.GetProperty(property).ValueKind);
        Assert.Empty(profile.GetProperty("qualifications").EnumerateArray());
        Assert.Empty(profile.GetProperty("departments").EnumerateArray());

        await ChangeAsync(HttpMethod.Put, $"{id}/titles", new { academicRank = (string?)null, degree = (string?)null });
        await ChangeAsync(HttpMethod.Put, $"{id}/research", new { researchInterests = "  " });
        Assert.Equal(0L, await database.ReadAsync<long>("SELECT count(*) FROM lecturer_profiles WHERE user_id=@id", id));
        Assert.Empty(await database.ReadHistoryAsync(id));
    }

    [Fact]
    public async Task Titles_and_research_are_saved_separately_and_recorded_once()
    {
        var id = await CreateLecturerAsync();
        var longest = string.Concat(Enumerable.Repeat("😀", 2000));
        await ChangeAsync(HttpMethod.Put, $"{id}/research", new { researchInterests = " Học máy \n" });
        await ChangeAsync(HttpMethod.Put, $"{id}/titles", new { academicRank = "PGS", degree = "TS" });
        await ChangeAsync(HttpMethod.Put, $"{id}/titles", new { academicRank = "PGS", degree = "TS" });
        await ChangeAsync(HttpMethod.Put, $"{id}/research", new { researchInterests = "Học máy" });
        await ChangeAsync(HttpMethod.Put, $"{id}/titles", new { academicRank = (string?)null, degree = "TSKH" });
        await ChangeAsync(HttpMethod.Put, $"{id}/research", new { researchInterests = longest });

        var profile = await ReadAsync(database.Admin, id);
        Assert.Equal((null, "TSKH", longest), (profile.GetProperty("academicRank").GetString(),
            profile.GetProperty("degree").GetString(), profile.GetProperty("researchInterests").GetString()));

        var history = await database.ReadHistoryAsync(id);
        Assert.Equal(["lecturer.research_changed", "lecturer.titles_changed", "lecturer.titles_changed", "lecturer.research_changed"],
            history.Select(row => row.Action));
        AssertRecordedByAdmin(history, "lecturer_profiles");
        AssertJson(new { researchInterests = (string?)null }, history[0].Old);
        AssertJson(new { researchInterests = "Học máy" }, history[0].New);
        AssertJson(new { academicRank = (string?)null, degree = (string?)null }, history[1].Old);
        AssertJson(new { academicRank = "PGS", degree = "TS" }, history[1].New);
        AssertJson(new { academicRank = "PGS", degree = "TS" }, history[2].Old);
        AssertJson(new { academicRank = (string?)null, degree = "TSKH" }, history[2].New);
    }

    [Fact]
    public async Task Qualifications_are_added_changed_and_deleted_with_history()
    {
        var userId = await CreateLecturerAsync();
        var first = Qualification(" Tiến sĩ ", fieldOfStudy: " Khoa học máy tính ", issuer: " Đại học Huế ", issuedYear: 1950);
        using var request = DatabaseFixture.CreateWriteRequest(HttpMethod.Post, $"{LecturersPath}/{userId}/qualifications", first);
        using var response = await database.Admin.SendAsync(request, Cancel);
        var created = await response.Content.ReadFromJsonAsync<JsonElement>(Cancel);
        var id = created.GetProperty("id").GetGuid();
        AssertJson(new
        {
            id,
            kind = "EDUCATION",
            title = "Tiến sĩ",
            fieldOfStudy = "Khoa học máy tính",
            issuer = "Đại học Huế",
            issuedYear = 1950,
        }, created);

        var second = Qualification("IELTS", "LANGUAGE", " ", "British Council", CurrentYear);
        await ChangeAsync(HttpMethod.Put, $"{userId}/qualifications/{id}", first, HttpStatusCode.OK);
        await ChangeAsync(HttpMethod.Put, $"{userId}/qualifications/{id}", second, HttpStatusCode.OK);
        await ChangeAsync(HttpMethod.Delete, $"{userId}/qualifications/{id}", null);
        await ChangeAsync(HttpMethod.Delete, $"{userId}/qualifications/{id}", null, HttpStatusCode.NotFound);

        var history = await database.ReadHistoryAsync(id);
        Assert.Equal(["qualification.created", "qualification.updated", "qualification.deleted"], history.Select(row => row.Action));
        AssertRecordedByAdmin(history, "lecturer_qualifications");
        var before = new { userId, kind = "EDUCATION", title = "Tiến sĩ", fieldOfStudy = "Khoa học máy tính", issuer = "Đại học Huế", issuedYear = 1950 };
        var after = new { userId, kind = "LANGUAGE", title = "IELTS", fieldOfStudy = (string?)null, issuer = "British Council", issuedYear = CurrentYear };
        AssertJson(null, history[0].Old);
        AssertJson(before, history[0].New);
        AssertJson(before, history[1].Old);
        AssertJson(after, history[1].New);
        AssertJson(after, history[2].Old);
        AssertJson(null, history[2].New);
    }

    [Fact]
    public async Task Qualifications_are_listed_newest_first_then_by_title()
    {
        var id = await CreateLecturerAsync();
        foreach (var (title, issuedYear) in new[] { ("B2", 2010), ("C1", 2020), ("A1", 2010) })
            await AddQualificationAsync(database.Admin, id, Qualification(title, "LANGUAGE", issuedYear: issuedYear));
        var profile = await ReadAsync(database.Admin, id);
        Assert.Equal(["C1", "A1", "B2"], profile.GetProperty("qualifications").EnumerateArray().Select(row => row.GetProperty("title").GetString()));
    }

    [Fact]
    public async Task Wrong_values_are_refused_with_the_name_of_the_field()
    {
        var id = await CreateLecturerAsync();
        var qualification = await AddQualificationAsync(database.Admin, id, Qualification());
        var year = $"Năm cấp phải từ 1950 đến {CurrentYear}.";
        const string title = "Tên văn bằng, chứng chỉ cần từ 2 đến 200 ký tự.";
        const string issuer = "Nơi cấp cần từ 2 đến 200 ký tự.";
        foreach (var (body, expected) in new (object, string)[]
        {
            (Qualification(kind: "OTHER"), "Loại văn bằng, chứng chỉ không hợp lệ."),
            (new { title = "Tiến sĩ", issuer = "Đại học", issuedYear = 2000 }, "Loại văn bằng, chứng chỉ không hợp lệ."),
            (Qualification(" x "), title),
            (Qualification(new string('x', 201)), title),
            (Qualification("a\0b"), title),
            (Qualification(issuer: ""), issuer),
            (Qualification(issuer: new string('x', 201)), issuer),
            (Qualification(kind: "LANGUAGE", fieldOfStudy: "Toán"), "Ngành đào tạo chỉ dùng cho văn bằng đào tạo."),
            (Qualification(fieldOfStudy: new string('x', 201)), "Ngành đào tạo tối đa 200 ký tự."),
            (Qualification(issuedYear: null), year),
            (Qualification(issuedYear: 1949), year),
            (Qualification(issuedYear: CurrentYear + 1), year),
            (Qualification(issuedYear: int.MaxValue), year),
        })
        {
            await AssertRefusedAsync(HttpMethod.Post, $"{id}/qualifications", body, expected);
            await AssertRefusedAsync(HttpMethod.Put, $"{id}/qualifications/{qualification}", body, expected);
        }
        await AssertRefusedAsync(HttpMethod.Put, $"{id}/titles", new { academicRank = "TS" }, "Học hàm không hợp lệ.");
        await AssertRefusedAsync(HttpMethod.Put, $"{id}/titles", new { degree = "" }, "Học vị không hợp lệ.");
        await AssertRefusedAsync(HttpMethod.Put, $"{id}/research", new { researchInterests = new string('x', 2001) },
            "Hướng nghiên cứu tối đa 2000 ký tự.");

        Assert.Empty(await database.ReadHistoryAsync(id));
        Assert.Single(await database.ReadHistoryAsync(qualification));
        Assert.Single((await ReadAsync(database.Admin, id)).GetProperty("qualifications").EnumerateArray());
    }

    [Fact]
    public async Task The_same_qualification_twice_is_a_conflict_for_one_person_only()
    {
        var id = await CreateLecturerAsync();
        await AddQualificationAsync(database.Admin, id, Qualification());
        var other = await AddQualificationAsync(database.Admin, id, Qualification("Thạc sĩ"));
        await AddQualificationAsync(database.Admin, await CreateLecturerAsync(), Qualification());

        var expected = (HttpStatusCode.Conflict, "Văn bằng, chứng chỉ này đã có trong hồ sơ.");
        var duplicate = Qualification(" Tiến sĩ ", fieldOfStudy: "Toán");
        Assert.Equal(expected, await WriteAsync(database.Admin, HttpMethod.Post, $"{LecturersPath}/{id}/qualifications", duplicate));
        Assert.Equal(expected, await WriteAsync(database.Admin, HttpMethod.Put, $"{LecturersPath}/{id}/qualifications/{other}", duplicate));
        Assert.Single(await database.ReadHistoryAsync(other));
        Assert.Equal(2, (await ReadAsync(database.Admin, id)).GetProperty("qualifications").GetArrayLength());
    }

    [Fact]
    public async Task A_qualification_is_only_reachable_through_its_owner()
    {
        var (owner, other) = (await CreateLecturerAsync(), await CreateLecturerAsync());
        var id = await AddQualificationAsync(database.Admin, owner, Qualification());
        foreach (var path in new[] { $"{other}/qualifications/{id}", $"{owner}/qualifications/{Guid.NewGuid()}" })
        {
            await ChangeAsync(HttpMethod.Put, path, Qualification("Thạc sĩ"), HttpStatusCode.NotFound);
            await ChangeAsync(HttpMethod.Delete, path, null, HttpStatusCode.NotFound);
        }
        Assert.Single(await database.ReadHistoryAsync(id));
        Assert.Single((await ReadAsync(database.Admin, owner)).GetProperty("qualifications").EnumerateArray());
    }

    [Fact]
    public async Task Parallel_changes_to_one_profile_are_all_recorded_with_the_right_old_values()
    {
        var id = await CreateLecturerAsync();
        var texts = Enumerable.Range(1, 12).Select(number => $"Hướng {number}").ToArray();
        await Task.WhenAll(texts.Select(text => ChangeAsync(HttpMethod.Put, $"{id}/research", new { researchInterests = text })));

        var history = await database.ReadHistoryAsync(id);
        Assert.Equal(texts.Length, history.Count);
        var next = history.ToDictionary(row => ReadText(row.Old) ?? "", row => ReadText(row.New)!);
        var chain = new List<string>();
        for (var text = ""; next.TryGetValue(text, out var following); text = following) chain.Add(following);
        Assert.Equal(texts.Order(), chain.Order());
        Assert.Equal(chain[^1], (await ReadAsync(database.Admin, id)).GetProperty("researchInterests").GetString());

        static string? ReadText(JsonElement? value) => value!.Value.GetProperty("researchInterests").GetString();
    }

    [Fact]
    public async Task People_who_change_each_other_in_parallel_do_not_deadlock()
    {
        var people = new List<(Guid Id, HttpClient Browser)>();
        for (var number = 0; number < 2; number++)
        {
            var id = await CreateLecturerAsync();
            var secretary = await database.AddAssignmentAsync(id, "Secretary");
            var browser = database.SignIn(id);
            await SwitchAsync(browser, secretary);
            people.Add((id, browser));
        }

        var changes = Enumerable.Range(0, 20).Select(number => WriteAsync(people[number % 2].Browser, HttpMethod.Put,
            $"{LecturersPath}/{people[(number + 1) % 2].Id}/research", new { researchInterests = $"Hướng {number}" }));
        var grants = people.Select(person => WriteAsync(database.Admin, HttpMethod.Post, $"/api/v1/users/{person.Id}/assignments",
            new { role = "ViceDean", facultyId = database.OwnFaculty, portfolio = "training" }));
        Assert.All(await Task.WhenAll(changes.Concat(grants)), result => Assert.Equal(HttpStatusCode.NoContent, result.Status));
        foreach (var (id, browser) in people)
        {
            Assert.Equal(10, (await database.ReadHistoryAsync(id)).Count);
            browser.Dispose();
        }
    }

    [Fact]
    public async Task A_change_is_undone_when_its_history_cannot_be_written()
    {
        await using var separate = new DatabaseFixture();
        await separate.InitializeAsync();
        var id = await separate.CreateAccountAsync("unchanged", "Lecturer");
        var qualification = await AddQualificationAsync(separate.Admin, id, Qualification());
        await using (var refuse = separate.Source.CreateCommand("""
            CREATE TRIGGER refuse_history BEFORE INSERT ON audit_logs FOR EACH ROW EXECUTE FUNCTION refuse_audit_log_change()
            """))
            await refuse.ExecuteNonQueryAsync(Cancel);
        var before = await ReadAsync(separate.Admin, id);

        foreach (var (method, path, body) in new (HttpMethod, string, object?)[]
        {
            (HttpMethod.Put, "titles", new { degree = "TS" }),
            (HttpMethod.Put, "research", new { researchInterests = "Dữ liệu" }),
            (HttpMethod.Post, "qualifications", Qualification("Thạc sĩ")),
            (HttpMethod.Put, $"qualifications/{qualification}", Qualification("Thạc sĩ")),
            (HttpMethod.Delete, $"qualifications/{qualification}", null),
        })
            Assert.Equal(HttpStatusCode.InternalServerError, await DatabaseFixture.WriteAsync(separate.Admin, method, $"{LecturersPath}/{id}/{path}", body));
        Assert.True(JsonElement.DeepEquals(before, await ReadAsync(separate.Admin, id)));
    }

    private Task<Guid> CreateLecturerAsync() => database.CreateAccountAsync($"profile-{Guid.NewGuid():N}", "Lecturer");

    private async Task ChangeAsync(HttpMethod method, string path, object? body, HttpStatusCode expected = HttpStatusCode.NoContent) =>
        Assert.Equal(expected, await DatabaseFixture.WriteAsync(database.Admin, method, $"{LecturersPath}/{path}", body));

    private async Task AssertRefusedAsync(HttpMethod method, string path, object body, string detail) =>
        Assert.Equal((HttpStatusCode.BadRequest, detail), await WriteAsync(database.Admin, method, $"{LecturersPath}/{path}", body));

    private void AssertRecordedByAdmin(List<DatabaseFixture.HistoryRow> history, string recordType) =>
        Assert.All(history, row => Assert.Equal((database.UserFor("Admin"), recordType, ApiFactory.CallerAddress),
            (row.UserId!.Value, row.RecordType, row.Address!)));

    private static void AssertJson(object? expected, JsonElement? actual)
    {
        if (expected is null) Assert.Null(actual);
        else Assert.True(JsonElement.DeepEquals(JsonSerializer.SerializeToElement(expected), actual!.Value), actual.ToString());
    }
}
