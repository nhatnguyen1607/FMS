using System.Net;
using System.Text.Json;
using Fms.Lecturers.Endpoints;
using static Fms.Api.Tests.WorkloadScenario;

namespace Fms.Api.Tests;

public sealed class WorkloadRuleTests(DatabaseFixture database)
{
    [Theory]
    [InlineData("K_SIZE", "Hệ số sĩ số lớp")]
    [InlineData("K_LANG_VI", "Hệ số lớp dạy bằng tiếng Việt")]
    [InlineData("K_LANG_EN", "Hệ số lớp dạy bằng tiếng Anh")]
    public void Teaching_coefficients_start_at_one_hundredth(string code, string name)
    {
        var rule = new RuleInput(code, code == "K_SIZE" ? 0 : null, 0);
        var sheet = new RuleSheetInput(2026, null, [rule]);
        var problem = sheet.Read(out _);
        Assert.Contains($"{name} từ 0,01 đến 10", problem);
        Assert.DoesNotContain(code, problem);
        Assert.Null((sheet with { Rules = [rule with { Value = 0.01m }] }).Read(out _));
    }

    [Fact]
    public async Task The_indexed_paper_target_is_a_whole_limit_and_cannot_close_a_year()
    {
        var scenario = await CreateAsync(database);
        await scenario.SetEveryQuotaAsync();
        const string target = "INDEXED_PAPER_TARGET";
        foreach (var value in new[] { 0m, 1.1m, 10001m })
            Assert.Equal(HttpStatusCode.BadRequest, (await SaveRulesAsync(scenario.Secretary, [Rule(target, value)])).Status);
        await scenario.DecideRulesAsync(Rule(target, 1));
        Assert.Empty(Waiting(await ReadRulesAsync(scenario.Dean)));
        Assert.Equal(HttpStatusCode.Conflict, (await scenario.CloseAsync()).Status);
        var page = await ReadListAsync(scenario.Dean);
        foreach (var part in new[] { "teaching", "research" })
            foreach (var field in new[] { "hours", "quota", "percent" })
                Assert.Equal(JsonValueKind.Null, page.GetProperty("faculty").GetProperty(part).GetProperty(field).ValueKind);
        Assert.Equal(Done, await SaveRulesAsync(scenario.Secretary, [Rule(target, 10000)]));
        Assert.Equal([target], Waiting(await ReadRulesAsync(scenario.Dean)));
    }

    [Fact]
    public async Task The_secretary_enters_and_only_the_dean_approves()
    {
        var scenario = await CreateAsync(database);
        foreach (var browser in new[] { scenario.Dean, scenario.ViceDean, scenario.Head, scenario.Lecturer })
            Assert.Equal(HttpStatusCode.Forbidden, (await SaveRulesAsync(browser, AllRules())).Status);
        Assert.Equal(HttpStatusCode.Forbidden, await SendAsync(database.Admin, HttpMethod.Put, RulesPath));
        Assert.Equal(Done, await SaveRulesAsync(scenario.Secretary, AllRules()));

        foreach (var browser in new[] { scenario.Secretary, scenario.ViceDean, scenario.Head, scenario.Lecturer })
            Assert.Equal(HttpStatusCode.Forbidden, (await ApproveRulesAsync(browser)).Status);
        Assert.Equal(HttpStatusCode.Forbidden, await SendAsync(database.Admin, HttpMethod.Post, $"{RulesPath}/approve"));
        Assert.Equal(Done, await ApproveRulesAsync(scenario.Dean));
        Assert.Equal((HttpStatusCode.Conflict, "Không có số nào đang chờ duyệt."), await ApproveRulesAsync(scenario.Dean));
        Assert.Equal(["faculty_rules.saved", "faculty_rules.approved"], (await database.ReadHistoryAsync(scenario.Faculty)).Select(row => row.Action));
    }

    [Fact]
    public async Task Everybody_in_the_faculty_reads_the_numbers_and_others_do_not()
    {
        var scenario = await CreateAsync(database);
        await scenario.DecideRulesAsync();
        foreach (var browser in new[] { scenario.Dean, scenario.ViceDean, scenario.Head, scenario.Lecturer })
        {
            var sheet = await ReadRulesAsync(browser);
            Assert.Equal(11, sheet.GetProperty("rules").GetArrayLength());
            Assert.False(sheet.GetProperty("canEdit").GetBoolean());
        }
        Assert.True((await ReadRulesAsync(scenario.Secretary)).GetProperty("canEdit").GetBoolean());

        var path = $"{RulesPath}?academicYear={Year}";
        Assert.Equal(HttpStatusCode.Forbidden, await ResearchScenario.StatusAsync(database.Admin, path));
        Assert.Equal(database.OwnFaculty, (await ReadRulesAsync(database.Dean)).GetProperty("facultyId").GetGuid());
    }

    [Fact]
    public async Task Changes_need_the_app_header_and_the_version_that_was_read()
    {
        var scenario = await CreateAsync(database);
        await scenario.DecideRulesAsync();
        var body = new { academicYear = Year, version = (string?)null, rules = AllRules(20) };
        Assert.Equal(HttpStatusCode.Conflict, (await ThesisScenario.WriteAsync(scenario.Secretary, HttpMethod.Put, RulesPath, body)).Status);
        Assert.Equal(HttpStatusCode.Conflict, (await ThesisScenario.WriteAsync(scenario.Dean, HttpMethod.Post, $"{RulesPath}/approve", body)).Status);
        Assert.Equal(HttpStatusCode.BadRequest, (await ThesisScenario.WriteAsync(scenario.Secretary, HttpMethod.Put, RulesPath, body, false)).Status);
        Assert.Equal(HttpStatusCode.BadRequest,
            (await ThesisScenario.WriteAsync(scenario.Dean, HttpMethod.Post, $"{RulesPath}/approve", body, false)).Status);
    }

    [Fact]
    public async Task Only_a_changed_number_and_its_group_lose_the_approval()
    {
        var scenario = await CreateAsync(database);
        await scenario.DecideRulesAsync();
        Assert.Equal(Done, await SaveRulesAsync(scenario.Secretary, AllRules()));
        Assert.Empty(Waiting(await ReadRulesAsync(scenario.Dean)));

        object[] changed = [.. AllRules().Skip(7), Rule("K_SIZE", 1, 0), Rule("K_SIZE", 1.3m, 61), Rule("K_LANG_VI", 1), Rule("HOURS_PER_CREDIT", 15),
            Rule("THESIS_WEIGHT_SUPERVISOR", 20), Rule("THESIS_WEIGHT_REVIEWER", 40)];
        Assert.Equal(Done, await SaveRulesAsync(scenario.Secretary, changed));
        var sheet = await ReadRulesAsync(scenario.Dean);
        Assert.Equal(["K_SIZE", "K_SIZE", "THESIS_WEIGHT_COUNCIL", "THESIS_WEIGHT_REVIEWER", "THESIS_WEIGHT_SUPERVISOR"], Waiting(sheet));
        Assert.DoesNotContain(sheet.GetProperty("rules").EnumerateArray(), rule => CodeOf(rule) == "THESIS_HOURS");
        Assert.True(sheet.GetProperty("canApprove").GetBoolean());
        Assert.Equal([60m, null], sheet.GetProperty("rules").EnumerateArray().Where(rule => CodeOf(rule) == "K_SIZE")
            .Select(rule => rule.GetProperty("rule").GetProperty("max") is { ValueKind: JsonValueKind.Number } max ? max.GetDecimal() : (decimal?)null));
    }

    [Theory]
    [InlineData("""[{"code":"OTHER","value":1}]""", "không hợp lệ")]
    [InlineData("""[null]""", "không hợp lệ")]
    [InlineData("""[{"code":"PASS_MARK","value":11}]""", "Mức điểm đạt từ 0 đến 10")]
    [InlineData("""[{"code":"PASS_MARK","value":4.555}]""", "hai chữ số thập phân")]
    [InlineData("""[{"code":"SUPERVISED_THESES","value":2.5}]""", "số nguyên")]
    [InlineData("""[{"code":"THESIS_HOURS","value":-1}]""", "khoảng cho phép")]
    [InlineData("""[{"code":"THESIS_HOURS"}]""", "khoảng cho phép")]
    [InlineData("""[{"code":"THESIS_HOURS","value":1},{"code":"THESIS_HOURS","value":2}]""", "chỉ nhập một lần")]
    [InlineData("""[{"code":"K_SIZE","min":1,"value":1}]""", "bắt đầu từ 0")]
    [InlineData("""[{"code":"K_SIZE","value":1}]""", "bắt đầu từ 0")]
    [InlineData("""[{"code":"K_SIZE","min":0,"value":1},{"code":"K_SIZE","min":0,"value":2}]""", "số khác nhau")]
    [InlineData("""[{"code":"K_SIZE","min":0,"value":1},{"code":"K_SIZE","min":40.5,"value":2}]""", "số nguyên")]
    [InlineData("""[{"code":"THESIS_WEIGHT_COUNCIL","value":100}]""", "đủ ba trọng số")]
    [InlineData("""[{"code":"THESIS_WEIGHT_COUNCIL","value":40},{"code":"THESIS_WEIGHT_REVIEWER","value":30},{"code":"THESIS_WEIGHT_SUPERVISOR","value":20}]""",
        "tổng đúng 100%")]
    public async Task Wrong_numbers_are_refused(string rules, string problem)
    {
        var scenario = await CreateAsync(database);
        var (status, detail) = await ThesisScenario.WriteAsync(scenario.Secretary, HttpMethod.Put, RulesPath,
            new { academicYear = Year, rules = JsonSerializer.Deserialize<JsonElement>(rules) });
        Assert.Equal(HttpStatusCode.BadRequest, status);
        Assert.Contains(problem, detail);
    }

    [Fact]
    public async Task A_year_that_the_training_office_did_not_send_is_refused()
    {
        var scenario = await CreateAsync(database);
        Assert.Equal(HttpStatusCode.BadRequest, (await SaveRulesAsync(scenario.Secretary, AllRules(), 2009)).Status);
    }

    [Fact]
    public async Task Hours_of_approved_classes_follow_the_approved_numbers()
    {
        var scenario = await CreateAsync(database);
        var (_, small) = await scenario.AddClassAsync(students: 60);
        var (_, large) = await scenario.AddClassAsync(students: 61);
        Assert.Equal(Done, await SaveRulesAsync(scenario.Secretary, AllRules()));
        Assert.Equal((null, null), (await HoursAsync(small), await HoursAsync(large)));
        Assert.Equal(Done, await ApproveRulesAsync(scenario.Dean));
        Assert.Equal((45m, 54m), (await HoursAsync(small), await HoursAsync(large)));

        Assert.Equal(Done, await SaveRulesAsync(scenario.Secretary, AllRules(hoursPerCredit: 20)));
        Assert.Null(await HoursAsync(small));
        Assert.Equal(Done, await ApproveRulesAsync(scenario.Dean));
        Assert.Equal(60m, await HoursAsync(small));

        async Task<decimal?> HoursAsync(Guid section) => await scenario.ReadAsync<object>(
            $"SELECT converted_hours FROM teaching_assignments WHERE section_id='{section}'") as decimal?;
    }

    [Fact]
    public async Task Coefficients_that_make_impossible_hours_are_refused()
    {
        var scenario = await CreateAsync(database);
        await scenario.AddClassAsync();
        Assert.Equal(Done, await SaveRulesAsync(scenario.Secretary, [Rule("HOURS_PER_CREDIT", 100), Rule("K_SIZE", 10, 0), Rule("K_LANG_VI", 10)]));
        var (status, detail) = await ApproveRulesAsync(scenario.Dean);
        Assert.Equal(HttpStatusCode.BadRequest, status);
        Assert.Contains("Hệ số quá lớn", detail);
        Assert.Equal(3, Waiting(await ReadRulesAsync(scenario.Dean)).Count);
    }

    private static List<string> Waiting(JsonElement sheet) => [.. sheet.GetProperty("rules").EnumerateArray()
        .Where(rule => rule.GetProperty("approvedAt").ValueKind == JsonValueKind.Null).Select(CodeOf)];

    private static string CodeOf(JsonElement rule) => rule.GetProperty("rule").GetProperty("code").GetString()!;

    private static async Task<HttpStatusCode> SendAsync(HttpClient browser, HttpMethod method, string path) =>
        (await ThesisScenario.WriteAsync(browser, method, path, new { academicYear = Year, rules = AllRules() })).Status;
}
