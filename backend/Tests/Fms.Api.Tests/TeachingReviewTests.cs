using System.Net;
using static Fms.Api.Tests.TeachingScenario;

namespace Fms.Api.Tests;

public sealed class TeachingReviewTests(DatabaseFixture database)
{
    private const string PlanMessages = "SELECT count(*)::int FROM notifications WHERE record_type='teaching_plans' AND record_id=@id";

    [Fact]
    public async Task Opening_makes_one_draft_for_each_department_once_and_tells_the_heads()
    {
        var school = await TeachingScenario.CreateAsync(database);

        var plans = (await GetAsync(school.Secretary, PlansPath)).GetProperty("items").EnumerateArray().ToList();
        Assert.Equal(2, plans.Count);
        Assert.All(plans, item => Assert.Equal("DRAFT", item.GetProperty("plan").GetProperty("status").GetString()));
        Assert.Equal(1, await database.ReadAsync<int>(PlanMessages, school.Plan));
        Assert.Equal(["teaching_plan.opened"], (await database.ReadHistoryAsync(school.Plan)).Select(row => row.Action));

        Assert.Equal(HttpStatusCode.Conflict,
            (await WriteAsync(school.Secretary, HttpMethod.Post, $"{PlansPath}/open", new { semesterId = school.Semester })).Status);
        Assert.Equal(HttpStatusCode.BadRequest,
            (await WriteAsync(school.Secretary, HttpMethod.Post, $"{PlansPath}/open", new { semesterId = Guid.NewGuid() })).Status);
    }

    [Fact]
    public async Task Plan_that_is_empty_or_has_a_section_without_lecturer_is_not_submitted()
    {
        var school = await TeachingScenario.CreateAsync(database);
        Assert.Equal(HttpStatusCode.Conflict, (await school.MoveAsync(school.Head, "submit")).Status);
        await school.AddSectionAsync(school.Section("NO-LECTURER"));

        var (status, detail) = await school.MoveAsync(school.Head, "submit");
        Assert.Equal(HttpStatusCode.Conflict, status);
        Assert.Equal("Còn 1 lớp chưa có giảng viên: NO-LECTURER.", detail);
    }

    [Fact]
    public async Task Plan_goes_through_rejection_approval_and_reopening()
    {
        var school = await TeachingScenario.CreateAsync(database);
        var section = await school.SubmitOneSectionAsync();
        await AssertLockedAsync(school, section);
        Assert.Contains("DepartmentHead", (await school.ReadPlanAsync(school.Dean)).GetProperty("plan").GetProperty("submitterName").GetString());

        Assert.Equal(HttpStatusCode.BadRequest, (await school.MoveAsync(school.Dean, "reject", " ")).Status);
        Assert.Equal(HttpStatusCode.NoContent, (await school.MoveAsync(school.Dean, "reject", "Cân lại số giờ.")).Status);
        var rejected = (await school.ReadPlanAsync(school.Head)).GetProperty("plan");
        Assert.Equal("REJECTED", rejected.GetProperty("status").GetString());
        Assert.Equal("Cân lại số giờ.", rejected.GetProperty("reviewNote").GetString());
        Assert.Equal(HttpStatusCode.NoContent, (await AssignAsync(school.Head, section, await school.AddLecturerAsync())).Status);

        Assert.Equal(HttpStatusCode.NoContent, (await school.MoveAsync(school.Head, "submit")).Status);
        Assert.Equal(HttpStatusCode.NoContent, (await school.MoveAsync(school.Dean, "approve")).Status);
        await AssertLockedAsync(school, section);

        Assert.Equal(HttpStatusCode.BadRequest, (await school.MoveAsync(school.Dean, "reopen")).Status);
        Assert.Equal(HttpStatusCode.NoContent, (await school.MoveAsync(school.Dean, "reopen", "Đổi giảng viên.")).Status);
        Assert.Equal("DRAFT", (await school.ReadPlanAsync(school.Head)).GetProperty("plan").GetProperty("status").GetString());
        Assert.Equal(HttpStatusCode.NoContent, (await WriteAsync(school.Secretary, HttpMethod.Delete, $"{SectionsPath}/{section}")).Status);

        Assert.Equal(["teaching_plan.opened", "teaching_plan.submitted", "teaching_plan.rejected", "teaching_plan.submitted",
            "teaching_plan.approved", "teaching_plan.reopened"], (await database.ReadHistoryAsync(school.Plan)).Select(row => row.Action));
        Assert.Equal(6, await database.ReadAsync<int>(PlanMessages, school.Plan));
    }

    [Fact]
    public async Task Step_that_does_not_fit_the_status_is_refused()
    {
        var school = await TeachingScenario.CreateAsync(database);
        foreach (var step in new[] { "approve", "reject", "reopen" })
            Assert.Equal(HttpStatusCode.Conflict, (await school.MoveAsync(school.Dean, step, "Lý do")).Status);
        await school.SubmitOneSectionAsync();
        Assert.Equal(HttpStatusCode.Conflict, (await school.MoveAsync(school.Head, "submit")).Status);
        Assert.Equal(HttpStatusCode.Conflict, (await school.MoveAsync(school.Dean, "reopen", "Lý do")).Status);
    }

    [Fact]
    public async Task List_is_filtered_by_semester_department_and_status()
    {
        var school = await TeachingScenario.CreateAsync(database);
        await school.SubmitOneSectionAsync();

        async Task<int> CountAsync(string filters) =>
            (await GetAsync(school.Dean, $"{PlansPath}?{filters}")).GetProperty("total").GetInt32();
        Assert.Equal(2, await CountAsync($"semesterId={school.Semester}"));
        Assert.Equal(0, await CountAsync($"semesterId={Guid.NewGuid()}"));
        Assert.Equal(1, await CountAsync($"departmentId={school.OtherDepartment}"));
        Assert.Equal(1, await CountAsync("status=DEPT_PROPOSED"));
        Assert.Equal(HttpStatusCode.BadRequest, await LecturerScenario.GetStatusAsync(school.Dean, $"{PlansPath}?status=OPEN"));
    }

    private static async Task AssertLockedAsync(TeachingScenario school, Guid section)
    {
        Assert.Equal(HttpStatusCode.Conflict, (await AssignAsync(school.Head, section, null)).Status);
        Assert.Equal(HttpStatusCode.Conflict,
            (await WriteAsync(school.Secretary, HttpMethod.Put, $"{SectionsPath}/{section}", school.Section())).Status);
        Assert.Equal(HttpStatusCode.Conflict, (await WriteAsync(school.Secretary, HttpMethod.Delete, $"{SectionsPath}/{section}")).Status);
    }
}
