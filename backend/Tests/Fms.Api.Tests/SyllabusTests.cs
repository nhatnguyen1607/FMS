using System.Net;
using System.Text.Json;
using static Fms.Api.Tests.SyllabusScenario;

namespace Fms.Api.Tests;

/// <summary>Writing a syllabus: who sees and writes which course, versions, the matrix and two people at once.</summary>
public sealed class SyllabusTests(DatabaseFixture database)
{
    [Fact]
    public async Task Edit_history_preserves_the_previous_content_and_the_retained_file()
    {
        var scenario = await SyllabusScenario.CreateAsync(database);
        var id = await scenario.CreateDraftAsync(note: "Bản đầu");
        Assert.Equal(HttpStatusCode.NoContent, (await scenario.EditAsync(scenario.Head, id, [Clo("CLO3")], note: "Bản sửa")).Status);
        var history = await database.ReadHistoryAsync(id);
        var file = history[0].New!.Value.GetProperty("fileId").GetGuid();
        var edit = Assert.Single(history, row => row.Action == "syllabus.edited");
        var old = edit.Old!.Value;
        Assert.Equal("Bản đầu", old.GetProperty("content").GetProperty("changeNote").GetString());
        Assert.Equal("2,0", ReadLinks(old.GetProperty("content")));
        Assert.Equal(file, old.GetProperty("fileId").GetGuid());
        Assert.Equal(file, edit.New!.Value.GetProperty("fileId").GetGuid());
        Assert.Equal("Bản sửa", edit.New.Value.GetProperty("content").GetProperty("changeNote").GetString());
    }

    [Fact]
    public async Task Equal_cohorts_choose_the_greatest_program_id()
    {
        Assert.SkipUnless(database.IsAvailable, "Set FMS_TEST_DB to run the syllabus tests.");
        // The catalog enforces unique cohorts, so supply the tie locally to this query.
        var selected = await database.ReadAsync<int>($"""
            WITH programs(id, major_id, first_cohort) AS (VALUES (1, 1, 2025), (2, 1, 2025)),
                program_courses(program_id, course_id) AS (VALUES (1, @id), (2, @id))
            SELECT o.program_id FROM (VALUES (@id)) c(id)
            CROSS JOIN (VALUES (1, NULL), (2, NULL)) o(program_id, retired_at)
            WHERE {Fms.Syllabuses.Data.SyllabusSql.IsCurrentOutcome}
            """, Guid.NewGuid());
        Assert.Equal(2, selected);
    }

    [Fact]
    public async Task Every_role_sees_its_own_courses()
    {
        var scenario = await SyllabusScenario.CreateAsync(database);
        var id = await scenario.CreateDraftAsync();
        var paths = new[] { $"{SyllabusesPath}/courses/{scenario.Course}", $"{SyllabusesPath}/{id}/file" };
        foreach (var browser in new[] { scenario.Dean, scenario.ViceDean, scenario.Secretary, scenario.Head, scenario.Lecturer })
            foreach (var path in paths) Assert.Equal(HttpStatusCode.OK, await ResearchScenario.StatusAsync(browser, path));
        foreach (var browser in new[] { scenario.OtherLecturer, scenario.OtherHead, database.SignIn(database.UserFor("Dean")) })
            foreach (var path in paths) Assert.Equal(HttpStatusCode.NotFound, await ResearchScenario.StatusAsync(browser, path));
        foreach (var browser in new[] { database.Admin, scenario.ResearchViceDean })
            foreach (var path in paths.Append(SyllabusesPath)) Assert.Equal(HttpStatusCode.Forbidden, await ResearchScenario.StatusAsync(browser, path));
    }

    [Fact]
    public async Task Only_the_lecturers_of_the_course_and_its_department_head_write()
    {
        var scenario = await SyllabusScenario.CreateAsync(database);
        foreach (var browser in new[] { database.Admin, scenario.Dean, scenario.ViceDean, scenario.Secretary, scenario.ResearchViceDean })
            Assert.Equal(HttpStatusCode.Forbidden, (await SyllabusScenario.CreateAsync(browser, scenario.Course, [])).Status);
        foreach (var browser in new[] { scenario.OtherLecturer, scenario.OtherHead })
            Assert.Equal(HttpStatusCode.NotFound, (await SyllabusScenario.CreateAsync(browser, scenario.Course, [])).Status);
        Assert.Equal(HttpStatusCode.BadRequest, (await SaveAsync(scenario.Head, HttpMethod.Post, $"{SyllabusesPath}/courses/{scenario.Course}", [],
            file: ThesisScenario.Pdf(), includeHeader: false)).Status);

        var id = await scenario.CreateDraftAsync(scenario.Head);
        Assert.Equal(HttpStatusCode.NoContent, (await scenario.EditAsync(scenario.Lecturer, id, [Clo("CLO1")])).Status);
        foreach (var browser in new[] { database.Admin, scenario.Dean, scenario.ViceDean, scenario.Secretary })
        {
            Assert.Equal(HttpStatusCode.Forbidden, (await scenario.EditAsync(browser, id, [])).Status);
            Assert.Equal(HttpStatusCode.Forbidden, (await scenario.StepAsync(browser, id, "submit")).Status);
        }
    }

    [Theory]
    [InlineData("DRAFT")]
    [InlineData("DEPT_PROPOSED")]
    public async Task A_plan_that_is_not_approved_gives_no_right(string planStatus)
    {
        var scenario = await SyllabusScenario.CreateAsync(database);
        var (id, lecturer) = await scenario.AddPersonAsync("Lecturer", membership: scenario.OtherDepartment);
        await scenario.TeachAsync(scenario.Course, scenario.OtherDepartment, id, planStatus);
        Assert.Equal(HttpStatusCode.NotFound, (await SyllabusScenario.CreateAsync(lecturer, scenario.Course, [])).Status);
    }

    [Fact]
    public async Task A_course_has_one_open_version()
    {
        var scenario = await SyllabusScenario.CreateAsync(database);
        var results = await Task.WhenAll(SyllabusScenario.CreateAsync(scenario.Lecturer, scenario.Course, []), SyllabusScenario.CreateAsync(scenario.Head, scenario.Course, []));
        Assert.Equal([HttpStatusCode.OK, HttpStatusCode.Conflict], results.Select(result => result.Status).Order());
        Assert.False((await scenario.ReadCourseAsync(scenario.Head)).GetProperty("canCreate").GetBoolean());
    }

    [Fact]
    public async Task The_second_of_two_people_with_the_same_version_is_refused()
    {
        var scenario = await SyllabusScenario.CreateAsync(database);
        var id = await scenario.CreateDraftAsync();
        var version = await scenario.ReadVersionAsync(id);
        var results = await Task.WhenAll(scenario.EditAsync(scenario.Lecturer, id, [Clo("CLO1")], version), scenario.EditAsync(scenario.Head, id, [Clo("CLO1")], version));
        Assert.Equal([HttpStatusCode.NoContent, HttpStatusCode.Conflict], results.Select(result => result.Status).Order());
        Assert.Equal(HttpStatusCode.Conflict, (await scenario.StepAsync(scenario.Lecturer, id, "submit", version: version)).Status);
    }

    [Fact]
    public async Task The_matrix_is_saved_and_replaced()
    {
        var scenario = await SyllabusScenario.CreateAsync(database);
        var id = await scenario.CreateDraftAsync();
        Assert.Equal("2,0", ReadLinks(await scenario.ReadAsync(id)));
        Assert.Equal(HttpStatusCode.NoContent, (await scenario.EditAsync(scenario.Lecturer, id, [Clo("CLO1", scenario.Outcomes[2])])).Status);
        Assert.Equal("1", ReadLinks(await scenario.ReadAsync(id)));
    }

    [Fact]
    public async Task Only_outcomes_that_apply_to_the_course_can_be_linked()
    {
        var scenario = await SyllabusScenario.CreateAsync(database);
        var id = await scenario.CreateDraftAsync();
        var otherCourse = await scenario.AddCourseAsync(scenario.Department);
        var foreign = await scenario.AddOutcomeAsync(await scenario.AddProgramAsync(2020, otherCourse), "PLO1");
        await scenario.RetireAsync(scenario.Outcomes[2]);
        foreach (var link in new[] { foreign, scenario.Outcomes[2], Guid.NewGuid() })
            Assert.Equal(HttpStatusCode.Conflict, (await scenario.EditAsync(scenario.Lecturer, id, [Clo("CLO1", link)])).Status);
    }

    [Fact]
    public async Task Wrong_content_is_refused()
    {
        var scenario = await SyllabusScenario.CreateAsync(database);
        foreach (var wrong in new object[][] { [Clo("CLO1"), Clo("clo1")], [new { code = "", content = "x" }], [new { code = "CLO1", content = " " }], [null!] })
            Assert.Equal(HttpStatusCode.BadRequest, (await SyllabusScenario.CreateAsync(scenario.Lecturer, scenario.Course, wrong)).Status);
        var path = $"{SyllabusesPath}/courses/{scenario.Course}";
        Assert.Equal(HttpStatusCode.BadRequest, (await SaveAsync(scenario.Lecturer, HttpMethod.Post, path, [])).Status);
        Assert.Equal(HttpStatusCode.BadRequest, (await SaveAsync(scenario.Lecturer, HttpMethod.Post, path, [], file: "text"u8.ToArray())).Status);
        Assert.Empty((await scenario.ReadCourseAsync()).GetProperty("versions").EnumerateArray());
    }

    [Fact]
    public async Task An_approved_version_never_changes_and_a_change_makes_a_new_one()
    {
        var scenario = await SyllabusScenario.CreateAsync(database);
        var first = await scenario.ApproveNewAsync();
        var approved = (await scenario.ReadAsync(first)).GetRawText();
        Assert.Equal(HttpStatusCode.Conflict, (await scenario.EditAsync(scenario.Lecturer, first, [])).Status);
        Assert.Equal(HttpStatusCode.Conflict, (await scenario.StepAsync(scenario.Dean, first, "return", "Đổi ý")).Status);
        Assert.Equal(HttpStatusCode.Conflict, (await scenario.StepAsync(scenario.Lecturer, first, "submit")).Status);

        Assert.Equal(HttpStatusCode.BadRequest, (await SyllabusScenario.CreateAsync(scenario.Lecturer, scenario.Course, [])).Status);
        var second = await scenario.CreateDraftAsync(note: "Đổi CLO2");
        Assert.Equal(HttpStatusCode.NoContent, (await scenario.EditAsync(scenario.Lecturer, second, [Clo("CLO9")], note: "Đổi hết")).Status);
        Assert.Equal(approved, (await scenario.ReadAsync(first)).GetRawText());
        var summary = await FindAsync(scenario.Secretary, "status=DRAFT");
        Assert.Equal((1, "DRAFT"), (summary.GetProperty("approvedVersion").GetInt32(), summary.GetProperty("status").GetString()));
    }

    [Fact]
    public async Task The_list_counts_courses_by_status_and_filters()
    {
        var scenario = await SyllabusScenario.CreateAsync(database);
        await scenario.AddCourseAsync(scenario.OtherDepartment);
        var draft = await scenario.CreateDraftAsync();
        var all = await ResearchScenario.GetAsync(scenario.Dean, SyllabusesPath);
        Assert.Equal((2, 1, 1), (all.GetProperty("total").GetInt32(), all.GetProperty("counts").GetProperty("DRAFT").GetInt32(), all.GetProperty("counts").GetProperty("NONE").GetInt32()));
        Assert.Equal(JsonValueKind.Null, (await FindAsync(scenario.Head, "status=DRAFT")).GetProperty("waitingSince").ValueKind);
        Assert.Equal(Done, await scenario.StepAsync(scenario.Lecturer, draft, "submit"));
        var pending = await FindAsync(scenario.Head, "status=HEAD_REVIEW");
        Assert.Equal(JsonValueKind.String, pending.GetProperty("waitingSince").ValueKind);
        Assert.Equal("NONE", (await FindAsync(scenario.Dean, $"departmentId={scenario.OtherDepartment}")).GetProperty("status").GetString());
        Assert.Equal(1, (await ResearchScenario.GetAsync(scenario.Lecturer, SyllabusesPath)).GetProperty("total").GetInt32());
        Assert.Equal(HttpStatusCode.BadRequest, await ResearchScenario.StatusAsync(scenario.Dean, $"{SyllabusesPath}?status=OTHER"));
    }

    private static async Task<JsonElement> FindAsync(HttpClient browser, string filter) =>
        Assert.Single((await ResearchScenario.GetAsync(browser, $"{SyllabusesPath}?{filter}")).GetProperty("items").EnumerateArray());

    private static string ReadLinks(JsonElement version) =>
        string.Join(",", version.GetProperty("outcomes").EnumerateArray().Select(outcome => outcome.GetProperty("links").GetArrayLength()));
}
