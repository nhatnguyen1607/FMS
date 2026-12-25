using System.Net;
using System.Text.Json;
using Fms.Theses.Models;
using static Fms.Api.Tests.WorkloadScenario;

namespace Fms.Api.Tests;

public sealed class ThesisGradeTests(DatabaseFixture database)
{
    [Theory]
    [InlineData(8.5, 7, 8.25, 7.95, "PASSED")]
    [InlineData(5, 5, 4.99, 5, "PASSED")]
    [InlineData(5, 4.95, 5, 4.99, "FAILED")]
    [InlineData(0, 0, 0, 0, "FAILED")]
    public void The_rounded_score_decides(double supervisor, double reviewer, double council, double final, string status) =>
        Assert.Equal(((decimal)final, status), new GradeStandard(30, 30, 40, 5).Grade((decimal)supervisor, (decimal)reviewer, (decimal)council));

    [Fact]
    public async Task Approving_the_numbers_grades_theses_that_were_scored_before()
    {
        var scenario = await ThesisScenario.CreateAsync(database);
        var (_, thesis) = await scenario.ApproveCouncilAsync();
        Assert.Equal(Done, await scenario.SaveScoresAsync(thesis));
        Assert.Equal(("IN_PROGRESS", null), await ResultAsync(scenario, thesis));
        Assert.Equal(Done, await SaveRulesAsync(scenario.Secretary, AllRules(), 2026));
        Assert.Equal(("IN_PROGRESS", null), await ResultAsync(scenario, thesis));
        Assert.Equal(Done, await ApproveRulesAsync(scenario.Dean, 2026));
        Assert.Equal(("PASSED", 7.95m), await ResultAsync(scenario, thesis));
        Assert.Contains("thesis.graded", (await database.ReadHistoryAsync(thesis)).Select(row => row.Action));
    }

    [Fact]
    public async Task A_new_pass_mark_does_not_change_a_result()
    {
        var (scenario, thesis) = await GradeOneAsync();
        Assert.Equal(Done, await SaveRulesAsync(scenario.Secretary, AllRules(passMark: 9), 2026));
        var (status, detail) = await scenario.SaveScoresAsync(thesis, 9);
        Assert.Equal(HttpStatusCode.Conflict, status);
        Assert.Contains("chờ Trưởng khoa duyệt", detail);
        Assert.Equal(Done, await ApproveRulesAsync(scenario.Dean, 2026));
        Assert.Equal(("PASSED", 7.95m), await ResultAsync(scenario, thesis));
    }

    [Fact]
    public async Task A_wrong_score_can_be_corrected_until_the_student_registers_again()
    {
        var (scenario, thesis) = await GradeOneAsync();
        Assert.Equal(Done, await scenario.SaveScoresAsync(thesis, 0));
        Assert.Equal(("FAILED", 4.65m), await ResultAsync(scenario, thesis));
        Assert.Equal(HttpStatusCode.Forbidden, (await scenario.SaveScoresAsync(thesis, 8, scenario.Supervisor)).Status);
        Assert.Equal(Done, await scenario.SaveScoresAsync(thesis, 8.25m));
        Assert.Equal(("PASSED", 7.95m), await ResultAsync(scenario, thesis));

        Assert.Equal(Done, await scenario.SaveScoresAsync(thesis, 0));
        var student = await database.ReadAsync<Guid>("SELECT student_id FROM theses WHERE id=@id", thesis);
        await scenario.RegisterAsync(student, scenario.NextSemester);
        var (status, detail) = await scenario.SaveScoresAsync(thesis, 8.25m);
        Assert.Equal(HttpStatusCode.Conflict, status);
        Assert.Contains("đã đăng ký lại", detail);
    }

    private async Task<(ThesisScenario Scenario, Guid Thesis)> GradeOneAsync()
    {
        var scenario = await ThesisScenario.CreateAsync(database);
        Assert.Equal(Done, await SaveRulesAsync(scenario.Secretary, AllRules(), 2026));
        Assert.Equal(Done, await ApproveRulesAsync(scenario.Dean, 2026));
        var (_, thesis) = await scenario.ApproveCouncilAsync();
        Assert.Equal(Done, await scenario.SaveScoresAsync(thesis));
        Assert.Equal(("PASSED", 7.95m), await ResultAsync(scenario, thesis));
        return (scenario, thesis);
    }

    private static async Task<(string?, decimal?)> ResultAsync(ThesisScenario scenario, Guid thesis)
    {
        var detail = await scenario.ReadAsync(thesis);
        var final = detail.GetProperty("scores").GetProperty("final");
        return (detail.GetProperty("thesis").GetProperty("status").GetString(), final.ValueKind == JsonValueKind.Null ? null : final.GetDecimal());
    }
}
