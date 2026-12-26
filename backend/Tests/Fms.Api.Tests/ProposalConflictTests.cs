using System.Net;
using System.Text.Json;
using Fms.Shared.Http;
using static Fms.Api.Tests.LabScenario;
using static Fms.Api.Tests.StudentProjectScenario;
using static System.Net.HttpStatusCode;

namespace Fms.Api.Tests;

/// <summary>People with two roles and people who act at the same moment.</summary>
public sealed class ProposalConflictTests(DatabaseFixture database)
{
    private const string EditedPlan = "Bạn là người sửa bản này nên người khác phải duyệt.";

    [Fact]
    public async Task A_dean_cannot_start_a_record_under_another_role_that_nobody_could_approve()
    {
        using var s = await StartAsync(database);
        await LecturerScenario.SwitchAsync(s.Dean, await database.AddAssignmentAsync(s.DeanId, "Lecturer", s.Faculty));
        Refused(await SendAsync(s.Dean, HttpMethod.Post, Projects, s.Draft()), Forbidden, "Trưởng khoa chưa đăng ký đề tài trên FMS được.");
        await LecturerScenario.SwitchAsync(s.Dean, await database.AddAssignmentAsync(s.DeanId, "Secretary", s.Faculty));
        Refused(await FormAsync(s.Dean, Conferences, s.Plan(), Pdf), Forbidden, "Trưởng khoa chưa lập kế hoạch hội thảo trên FMS được.");
        Assert.Equal(0, (await GetAsync(database.Admin, $"{Projects}?facultyId={s.Faculty}")).GetProperty("total").GetInt32());
    }

    [Fact]
    public async Task A_supervisor_who_becomes_dean_still_hands_in_the_report()
    {
        using var s = await StartAsync(database);
        var path = await s.RegisterAsync();
        Assert.Equal(Done, (await s.Decide(s.Vice, path, "endorse")).Status);
        Assert.Equal(Done, (await s.Decide(s.Dean, path, "approve")).Status);
        await LecturerScenario.SwitchAsync(s.Teacher, await database.AddAssignmentAsync(s.TeacherId, "Dean", s.Faculty));
        Assert.True((await GetAsync(s.Teacher, path)).GetProperty("actions").GetProperty("canSubmitReport").GetBoolean());
        Assert.Equal(Done, (await s.Upload(s.Teacher, path, "report")).Status);
        Assert.Equal(Forbidden, (await s.Upload(s.Dean, path, "report")).Status);
        Assert.Equal(Done, (await s.Upload(s.Secretary, path, "result")).Status);
    }

    [Fact]
    public async Task Of_two_people_who_act_on_the_same_project_only_one_succeeds()
    {
        using var s = await StartAsync(database);
        var path = await s.RegisterAsync();
        var version = await s.Version(path);
        await OneWins(SendAsync(s.Teacher, HttpMethod.Put, path, s.Draft("Tên mới", version: version)), s.Decide(s.Vice, path, "endorse", version));
        if ((await GetAsync(s.Dean, path)).GetProperty("state").GetString() == "ENDORSING")
            Assert.Equal(Done, (await s.Decide(s.Vice, path, "endorse")).Status);
        Assert.Equal(Done, (await s.Decide(s.Dean, path, "approve")).Status);
        Assert.Equal(Done, (await s.Upload(s.Teacher, path, "report")).Status);
        version = await s.Version(path);
        await OneWins(s.Upload(s.Teacher, path, "report", version: version), s.Upload(s.Secretary, path, "result", version: version));
    }

    [Fact]
    public async Task Of_two_uploads_of_proceedings_only_one_is_kept()
    {
        using var s = await StartAsync(database, false);
        var path = await s.ConferenceAsync();
        Assert.Equal(Done, (await s.Decide(s.Dean, path, "approve")).Status);
        var (_, another) = await s.PersonAsync("Secretary");
        var version = await s.Version(path);
        var first = ThesisScenario.Pdf("first");
        var second = ThesisScenario.Pdf("second");
        var firstWon = await OneWins(s.Upload(s.Secretary, path, "proceedings", file: first, version: version),
            s.Upload(another, path, "proceedings", file: second, version: version));
        Assert.Equal(firstWon ? first : second, await s.Teacher.GetByteArrayAsync(path + "/proceedings", Cancel));
    }

    [Fact]
    public async Task A_supervisor_who_changed_faculty_finds_students_of_the_faculty_of_the_project()
    {
        using var s = await StartAsync(database);
        var path = await s.RegisterAsync();
        var classmate = await s.StudentAsync();
        var elsewhere = await database.CreateFacultyAsync();
        var newcomer = await s.StudentAsync(elsewhere);
        await LecturerScenario.SwitchAsync(s.Teacher, await database.AddAssignmentAsync(s.TeacherId, "Lecturer", elsewhere));
        Assert.Equal([newcomer], await FoundAsync(s.Teacher, $"{Projects}/students"));
        Assert.Equal(new[] { s.Student, classmate }.Order(), (await FoundAsync(s.Teacher, $"{path}/students")).Order());
        Assert.Equal(NotFound, await StatusAsync(s.Training, $"{path}/students"));
        Assert.Equal(Forbidden, await StatusAsync(s.Dean, $"{path}/students"));
    }

    [Fact]
    public async Task Whoever_last_edited_a_plan_cannot_review_that_version_under_any_role()
    {
        using var s = await StartAsync(database);
        var path = await s.ConferenceAsync();
        await LecturerScenario.SwitchAsync(s.Vice, await database.AddAssignmentAsync(s.ViceId, "Secretary", s.Faculty));
        Assert.Equal(Done, (await FormAsync(s.Vice, path, s.Plan(version: await s.Version(path)), null, true)).Status);
        var research = await database.ReadAsync<Guid>("SELECT id FROM assignments WHERE user_id=@id AND role='ViceDean'", s.ViceId);
        await LecturerScenario.SwitchAsync(s.Vice, research);
        var seen = await GetAsync(s.Vice, path);
        Assert.Equal("APPROVING", seen.GetProperty("state").GetString());
        Assert.False(seen.GetProperty("mayDecide").GetBoolean());
        Refused(await s.Decide(s.Vice, path, "endorse"), Forbidden, EditedPlan);
        Refused(await s.Decide(s.Vice, path, "return"), Forbidden, EditedPlan);
        Assert.Equal(Done, (await FormAsync(s.Secretary, path, s.Plan(version: await s.Version(path)), null, true)).Status);
        Assert.True((await GetAsync(s.Vice, path)).GetProperty("mayDecide").GetBoolean());
        Assert.Equal(Done, (await s.Decide(s.Vice, path, "endorse")).Status);
        Assert.Equal(Done, (await s.Decide(s.Dean, path, "return")).Status);
        await LecturerScenario.SwitchAsync(s.Dean, await database.AddAssignmentAsync(s.DeanId, "Secretary", s.Faculty));
        Refused(await FormAsync(s.Dean, path, s.Plan(version: await s.Version(path)), null, true), Forbidden,
            "Trưởng khoa chưa lập kế hoạch hội thảo trên FMS được.");
    }

    private static async Task<Guid[]> FoundAsync(HttpClient browser, string path) =>
        [.. (await GetAsync(browser, path)).EnumerateArray().Select(student => student.GetProperty("id").GetGuid())];

    private static async Task<bool> OneWins(Task<(HttpStatusCode Status, JsonElement Body)> first, Task<(HttpStatusCode Status, JsonElement Body)> second)
    {
        var attempts = await Task.WhenAll(first, second);
        Refused(Assert.Single(attempts, attempt => attempt.Status != Done), Conflict, Refusal.Outdated.Message);
        return attempts[0].Status == Done;
    }
}
