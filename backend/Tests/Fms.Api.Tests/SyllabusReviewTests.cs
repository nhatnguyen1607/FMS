using System.Net;
using System.Text.Json;
using static Fms.Api.Tests.SyllabusScenario;

namespace Fms.Api.Tests;

/// <summary>The three approval steps of document 04, and outcomes of the programme that change on the way.</summary>
public sealed class SyllabusReviewTests(DatabaseFixture database)
{
    [Fact]
    public async Task Head_vice_dean_and_dean_approve_in_this_order()
    {
        var scenario = await SyllabusScenario.CreateAsync(database);
        var id = await scenario.CreateDraftAsync();
        Assert.Equal(HttpStatusCode.Conflict, (await scenario.StepAsync(scenario.Head, id, "approve")).Status);
        Assert.Equal(Done, await scenario.StepAsync(scenario.Lecturer, id, "submit"));

        (string Status, HttpClient Reviewer)[] steps = [("HEAD_REVIEW", scenario.Head), ("VICE_DEAN_REVIEW", scenario.ViceDean), ("DEAN_REVIEW", scenario.Dean)];
        foreach (var (status, reviewer) in steps)
        {
            Assert.Equal(status, await scenario.ReadStatusAsync(id));
            foreach (var step in new[] { "approve", "return" })
            {
                foreach (var other in steps.Where(other => other.Reviewer != reviewer))
                    Assert.Equal(HttpStatusCode.Conflict, (await scenario.StepAsync(other.Reviewer, id, step, "Chưa được")).Status);
                foreach (var other in new[] { database.Admin, scenario.Secretary, scenario.Lecturer, scenario.ResearchViceDean })
                    Assert.Equal(HttpStatusCode.Forbidden, (await scenario.StepAsync(other, id, step, "Chưa được")).Status);
                Assert.Equal(HttpStatusCode.NotFound, (await scenario.StepAsync(scenario.OtherHead, id, step, "Chưa được")).Status);
            }
            Assert.Equal(HttpStatusCode.Conflict, (await scenario.EditAsync(scenario.Lecturer, id, [])).Status);
            Assert.True((await scenario.ReadAsync(id, reviewer)).GetProperty("can").GetProperty("approve").GetBoolean());
            Assert.Equal(Done, await scenario.StepAsync(reviewer, id, "approve"));
        }
        var approved = await scenario.ReadAsync(id);
        Assert.Equal("APPROVED", approved.GetProperty("status").GetString());
        Assert.Equal(["syllabus.created", "syllabus.submitted", "syllabus.approved", "syllabus.approved", "syllabus.approved"], ReadHistory(approved, "action"));
        Assert.Equal([null, "DRAFT", "HEAD_REVIEW", "VICE_DEAN_REVIEW", "DEAN_REVIEW"], ReadHistory(approved, "step"));
    }

    [Fact]
    public async Task Without_a_vice_dean_for_training_the_dean_follows_the_head()
    {
        var scenario = await SyllabusScenario.CreateAsync(database, withViceDean: false);
        var id = await scenario.CreateDraftAsync();
        Assert.Equal(Done, await scenario.StepAsync(scenario.Lecturer, id, "submit"));
        Assert.Equal(Done, await scenario.StepAsync(scenario.Head, id, "approve"));
        Assert.Equal("DEAN_REVIEW", await scenario.ReadStatusAsync(id));
        Assert.Equal(Done, await scenario.StepAsync(scenario.Dean, id, "approve"));
        Assert.Equal("APPROVED", await scenario.ReadStatusAsync(id));
    }

    [Fact]
    public async Task A_syllabus_does_not_wait_for_a_vice_dean_who_has_left()
    {
        var scenario = await SyllabusScenario.CreateAsync(database);
        var id = await scenario.CreateDraftAsync();
        Assert.Equal(Done, await scenario.StepAsync(scenario.Lecturer, id, "submit"));
        Assert.Equal(Done, await scenario.StepAsync(scenario.Head, id, "approve"));
        await scenario.RemoveViceDeanAsync();
        Assert.Equal("DEAN_REVIEW", await scenario.ReadStatusAsync(id));
        Assert.Equal(Done, await scenario.StepAsync(scenario.Dean, id, "approve"));
        Assert.Equal("APPROVED", await scenario.ReadStatusAsync(id));
    }

    [Fact]
    public async Task A_head_who_wrote_the_syllabus_still_goes_through_every_step()
    {
        var scenario = await SyllabusScenario.CreateAsync(database);
        var id = await scenario.CreateDraftAsync(scenario.Head);
        Assert.Equal(Done, await scenario.StepAsync(scenario.Head, id, "submit"));
        Assert.Equal("HEAD_REVIEW", await scenario.ReadStatusAsync(id));
        Assert.Equal(Done, await scenario.StepAsync(scenario.Head, id, "approve"));
        Assert.Equal("VICE_DEAN_REVIEW", await scenario.ReadStatusAsync(id));
        Assert.Equal(HttpStatusCode.Conflict, (await scenario.StepAsync(scenario.Head, id, "approve")).Status);
    }

    [Fact]
    public async Task A_return_needs_a_reason_and_starts_the_steps_again()
    {
        var scenario = await SyllabusScenario.CreateAsync(database);
        var id = await scenario.CreateDraftAsync();
        Assert.Equal(Done, await scenario.StepAsync(scenario.Lecturer, id, "submit"));
        Assert.Equal(Done, await scenario.StepAsync(scenario.Head, id, "approve"));
        Assert.Equal(HttpStatusCode.BadRequest, (await scenario.StepAsync(scenario.ViceDean, id, "return", " ")).Status);
        Assert.Equal(Done, await scenario.StepAsync(scenario.ViceDean, id, "return", "Thiếu CLO3"));
        var returned = await scenario.ReadAsync(id, scenario.Lecturer);
        Assert.Equal(("RETURNED", "Thiếu CLO3"), (returned.GetProperty("status").GetString(), returned.GetProperty("returnReason").GetString()));

        Assert.Equal(HttpStatusCode.NoContent, (await scenario.EditAsync(scenario.Lecturer, id, [Clo("CLO3")])).Status);
        Assert.Equal(Done, await scenario.StepAsync(scenario.Lecturer, id, "submit"));
        Assert.Equal("HEAD_REVIEW", await scenario.ReadStatusAsync(id));
    }

    [Fact]
    public async Task An_approval_of_an_old_version_is_refused_and_two_at_once_count_once()
    {
        var scenario = await SyllabusScenario.CreateAsync(database);
        var id = await scenario.CreateDraftAsync();
        var old = await scenario.ReadVersionAsync(id);
        Assert.Equal(Done, await scenario.StepAsync(scenario.Lecturer, id, "submit"));
        Assert.Equal(HttpStatusCode.Conflict, (await scenario.StepAsync(scenario.Head, id, "approve", version: old)).Status);
        var version = await scenario.ReadVersionAsync(id);
        var results = await Task.WhenAll(scenario.StepAsync(scenario.Head, id, "approve", version: version), scenario.StepAsync(scenario.Head, id, "return", "Sai", version));
        Assert.Equal([HttpStatusCode.NoContent, HttpStatusCode.Conflict], results.Select(result => result.Status).Order());
    }

    [Fact]
    public async Task A_syllabus_without_outcomes_is_not_sent()
    {
        var scenario = await SyllabusScenario.CreateAsync(database);
        var id = await scenario.CreateDraftAsync();
        Assert.Equal(HttpStatusCode.NoContent, (await scenario.EditAsync(scenario.Lecturer, id, [])).Status);
        Assert.Equal(HttpStatusCode.Conflict, (await scenario.StepAsync(scenario.Lecturer, id, "submit")).Status);
    }

    [Fact]
    public async Task A_changed_programme_outcome_stops_a_draft_and_an_approval_but_can_be_corrected()
    {
        var scenario = await SyllabusScenario.CreateAsync(database);
        var id = await scenario.CreateDraftAsync();
        await scenario.RetireAsync(scenario.Outcomes[0]);
        Assert.Equal(HttpStatusCode.Conflict, (await scenario.StepAsync(scenario.Lecturer, id, "submit")).Status);
        Assert.Equal(HttpStatusCode.NoContent, (await scenario.EditAsync(scenario.Lecturer, id, [Clo("CLO1", scenario.Outcomes[1])])).Status);
        Assert.Equal(Done, await scenario.StepAsync(scenario.Lecturer, id, "submit"));

        await scenario.RetireAsync(scenario.Outcomes[1]);
        Assert.Equal(HttpStatusCode.Conflict, (await scenario.StepAsync(scenario.Head, id, "approve")).Status);
        Assert.Equal(Done, await scenario.StepAsync(scenario.Head, id, "return", "PLO đã đổi"));
    }

    [Fact]
    public async Task An_approved_matrix_keeps_an_outcome_that_changed_and_says_so()
    {
        var scenario = await SyllabusScenario.CreateAsync(database);
        var id = await scenario.ApproveNewAsync();
        Assert.Equal(0, (await scenario.ReadAsync(id)).GetProperty("outdatedLinks").GetInt32());
        await scenario.RetireAsync(scenario.Outcomes[0]);
        var version = await scenario.ReadAsync(id);
        Assert.Equal(("APPROVED", 1), (version.GetProperty("status").GetString(), version.GetProperty("outdatedLinks").GetInt32()));
        Assert.Contains(scenario.Outcomes[0], version.GetProperty("outcomes")[0].GetProperty("links").EnumerateArray().Select(link => link.GetGuid()));
        Assert.Contains((scenario.Outcomes[0], false), await ReadOutcomesAsync(scenario));
        Assert.True((await ResearchScenario.GetAsync(scenario.Dean, SyllabusesPath)).GetProperty("items")[0].GetProperty("isOutdated").GetBoolean());
    }

    [Fact]
    public async Task A_newer_programme_of_the_major_offers_its_own_outcomes()
    {
        var scenario = await SyllabusScenario.CreateAsync(database);
        var id = await scenario.ApproveNewAsync();
        var next = await scenario.AddOutcomeAsync(await scenario.AddProgramAsync(2027, scenario.Course), "PLO1");
        Assert.Equal(2, (await scenario.ReadAsync(id)).GetProperty("outdatedLinks").GetInt32());
        Assert.Equal([next], (await ReadOutcomesAsync(scenario)).Where(outcome => outcome.IsCurrent).Select(outcome => outcome.Id));
    }

    private static async Task<List<(Guid Id, bool IsCurrent)>> ReadOutcomesAsync(SyllabusScenario scenario) =>
        [.. (await scenario.ReadCourseAsync()).GetProperty("programs").EnumerateArray().SelectMany(program => program.GetProperty("outcomes").EnumerateArray())
            .Select(outcome => (outcome.GetProperty("id").GetGuid(), outcome.GetProperty("isCurrent").GetBoolean()))];

    private static string?[] ReadHistory(JsonElement version, string property) =>
        [.. version.GetProperty("history").EnumerateArray().Select(step => step.GetProperty(property).GetString())];
}
