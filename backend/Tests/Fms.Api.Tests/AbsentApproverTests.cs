using System.Net;
using System.Text.Json;
using static Fms.Api.Tests.EOfficeScenario;

namespace Fms.Api.Tests;

/// <summary>Work goes on while somebody who approves is away, and people outside a department can ask too.</summary>
public sealed class AbsentApproverTests(DatabaseFixture database)
{
    [Fact]
    public async Task A_tab_can_write_with_a_live_delegation_only()
    {
        using var scenario = await CreateAsync(database);
        var acting = await DelegateAsync(scenario, "ALL");
        scenario.Vice.DefaultRequestHeaders.Add("X-FMS-Assignment", acting.ToString());
        const string readAll = "/api/v1/notifications/read-all";
        Assert.Equal(HttpStatusCode.NoContent, await DatabaseFixture.WriteAsync(scenario.Vice, HttpMethod.Post, readAll));
        Assert.Equal(Done, (await WriteAsync(scenario.Dean, $"{Delegations}/{acting}/end")).Status);
        Assert.Equal(HttpStatusCode.Conflict, await DatabaseFixture.WriteAsync(scenario.Vice, HttpMethod.Post, readAll));
    }

    [Fact]
    public async Task The_dean_decides_for_a_head_only_after_48_hours_and_approves_both_steps_at_once()
    {
        using var scenario = await CreateAsync(database);
        var approved = await scenario.CreateRequestAsync(Form(submit: true));
        var rejected = await scenario.CreateRequestAsync(Form(submit: true));
        Assert.Equal(HttpStatusCode.Forbidden, (await scenario.MoveAsync(scenario.Dean, approved, "approve")).Status);
        Assert.Equal(0, await CountWaitingAsync(scenario.Dean));
        foreach (var id in new[] { approved, rejected }) await MakeOverdueAsync(id);

        Assert.Equal(2, await CountWaitingAsync(scenario.Dean));
        Assert.True((await scenario.ReadAsync(approved, scenario.Head)).GetProperty("actions").GetProperty("canDecide").GetBoolean());
        Assert.Equal(HttpStatusCode.NotFound, (await scenario.MoveAsync(scenario.OtherHead, approved, "approve")).Status);
        Assert.Equal(HttpStatusCode.NotFound, (await scenario.MoveAsync(scenario.ForeignDean, approved, "approve")).Status);
        Assert.Equal(Done, (await scenario.MoveAsync(scenario.Dean, approved, "approve")).Status);
        var steps = (await scenario.ReadAsync(approved)).GetProperty("steps");
        Assert.Equal("APPROVED", (await scenario.ReadAsync(approved)).GetProperty("status").GetString());
        Assert.All(steps.EnumerateArray(), step => Assert.Equal("APPROVED", step.GetProperty("result").GetString()));
        Assert.Equal([true, false], steps.EnumerateArray().Select(step => step.GetProperty("inPlace").GetBoolean()));
        Assert.Contains("request.decided_in_place", await RequestWorkflowTests.KindsAsync(scenario.Head, approved));

        await DelegateAsync(scenario, "REQUESTS");
        Assert.Equal(Done, (await scenario.MoveAsync(scenario.Vice, rejected, "reject", "Cần bổ sung")).Status);
        steps = (await scenario.ReadAsync(rejected)).GetProperty("steps");
        Assert.Equal(("REJECTED", true, true), (steps[0].GetProperty("result").GetString(), steps[0].GetProperty("inPlace").GetBoolean(),
            steps[0].GetProperty("byDelegation").GetBoolean()));
        Assert.Equal(JsonValueKind.Null, steps[1].GetProperty("result").ValueKind);
    }

    [Fact]
    public async Task A_vice_dean_works_as_the_dean_only_with_a_delegation_for_everything_and_only_until_it_ends()
    {
        using var scenario = await CreateAsync(database);
        Assert.Equal(HttpStatusCode.BadRequest, (await TryDelegateAsync(scenario, "SOMETHING")).Status);
        var requestsOnly = await DelegateAsync(scenario, "REQUESTS");
        Assert.Single(await ReadRolesAsync(scenario.Vice));
        Assert.Equal(Done, (await WriteAsync(scenario.Dean, $"{Delegations}/{requestsOnly}/end")).Status);

        var everything = await DelegateAsync(scenario, "ALL");
        var roles = await ReadRolesAsync(scenario.Vice);
        var acting = roles.Single(role => role.GetProperty("role").GetString() == "Dean");
        Assert.Equal(Date(await scenario.TodayAsync()), acting.GetProperty("actingUntil").GetString());
        Assert.Equal(scenario.Faculty, acting.GetProperty("facultyId").GetGuid());
        Assert.Equal(HttpStatusCode.Forbidden, await StatusAsync(scenario.Vice, WorkloadScenario.WorkloadsPath + "?academicYear=2026"));
        Assert.Equal(HttpStatusCode.Forbidden, await DatabaseFixture.WriteAsync(scenario.Author, HttpMethod.Post, "/api/v1/auth/scope",
            new { assignmentId = everything }));

        await LecturerScenario.SwitchAsync(scenario.Vice, everything);
        Assert.Equal(HttpStatusCode.OK, await StatusAsync(scenario.Vice, WorkloadScenario.WorkloadsPath + "?academicYear=2026"));
        Assert.Equal(HttpStatusCode.Forbidden, await StatusAsync(scenario.Vice, Delegations));
        Assert.Equal(HttpStatusCode.Forbidden, (await WriteAsync(scenario.Vice, WorkloadScenario.WorkloadsPath + "/close", new { academicYear = 2020 })).Status);
        var id = await scenario.CreateRequestAsync(Form(submit: true));
        Assert.Equal(Done, (await scenario.MoveAsync(scenario.Head, id, "approve")).Status);
        Assert.Equal(Done, (await scenario.MoveAsync(scenario.Vice, id, "approve")).Status);
        Assert.True((await scenario.ReadAsync(id)).GetProperty("steps")[1].GetProperty("byDelegation").GetBoolean());

        Assert.Equal(Done, (await WriteAsync(scenario.Dean, $"{Delegations}/{everything}/end")).Status);
        Assert.Single(await ReadRolesAsync(scenario.Vice));
        Assert.Equal(HttpStatusCode.Forbidden, await StatusAsync(scenario.Vice, WorkloadScenario.WorkloadsPath + "?academicYear=2026"));
    }

    [Fact]
    public async Task The_acting_dean_is_told_about_a_plan_and_reviews_it()
    {
        var teaching = await TeachingScenario.CreateAsync(database);
        var viceId = await teaching.AddPersonAsync("ViceDean", portfolio: "research");
        using var vice = database.SignIn(viceId);
        var today = await database.ReadAsync<DateOnly>("SELECT (now() AT TIME ZONE 'Asia/Ho_Chi_Minh')::date WHERE @id IS NOT NULL", teaching.Faculty);
        var (status, _) = await WriteAsync(teaching.Dean, Delegations, new { viceDeanId = viceId, startsOn = Date(today), endsOn = Date(today), covers = "ALL" });
        Assert.Equal(HttpStatusCode.OK, status);
        await using var submit = database.Source.CreateCommand("UPDATE teaching_plans SET status='DEPT_PROPOSED' WHERE id=@id");
        submit.Parameters.AddWithValue("id", teaching.Plan);
        await submit.ExecuteNonQueryAsync(Cancel);
        Assert.Equal(HttpStatusCode.Forbidden, (await teaching.MoveAsync(vice, "reject", "Cần xem lại")).Status);

        await LecturerScenario.SwitchAsync(vice, (await ReadRolesAsync(vice)).Single(role => role.GetProperty("role").GetString() == "Dean").GetProperty("id").GetGuid());
        Assert.Equal(Done, (await teaching.MoveAsync(vice, "reject", "Cần xem lại")).Status);
        await using var recipients = database.Source.CreateCommand($"SELECT count(*) FROM assignments WHERE user_id=@id AND {Fms.Shared.Infrastructure.Change.DeansOfFaculty}");
        recipients.Parameters.AddWithValue("id", viceId);
        recipients.Parameters.AddWithValue("place", teaching.Faculty);
        Assert.Equal(1L, await recipients.ExecuteScalarAsync(Cancel));
    }

    [Fact]
    public async Task A_vice_dean_and_a_secretary_send_their_own_requests_straight_to_the_dean()
    {
        using var scenario = await CreateAsync(database);
        await DelegateAsync(scenario, "ALL");
        foreach (var browser in new[] { scenario.Vice, scenario.Secretary })
        {
            var id = await scenario.CreateRequestAsync(Form(submit: true), browser);
            var request = await scenario.ReadAsync(id, browser);
            Assert.Equal("Dean", Assert.Single(request.GetProperty("steps").EnumerateArray()).GetProperty("role").GetString());
            Assert.Equal(JsonValueKind.Null, request.GetProperty("department").ValueKind);
            var version = await scenario.VersionAsync(id, browser);
            Assert.Equal(HttpStatusCode.Forbidden, (await scenario.MoveAsync(browser, id, "approve", version: version)).Status);
            Assert.Equal(HttpStatusCode.NotFound, await StatusAsync(scenario.Head, $"{Requests}/{id}"));
            Assert.Equal(Done, (await scenario.MoveAsync(scenario.Dean, id, "approve", version: version)).Status);
        }
        Assert.Equal(HttpStatusCode.BadRequest, (await SendAsync(scenario.Secretary, HttpMethod.Post, Requests, Form("CLASS_CHANGE"))).Status);

        // The acting Dean is still the author, so the own request waits for the Dean.
        var own = await scenario.CreateRequestAsync(Form(submit: true), scenario.Vice);
        var ownVersion = await scenario.VersionAsync(own, scenario.Vice);
        var acting = (await ReadRolesAsync(scenario.Vice)).Single(role => role.GetProperty("role").GetString() == "Dean").GetProperty("id").GetGuid();
        await LecturerScenario.SwitchAsync(scenario.Vice, acting);
        Assert.Equal(HttpStatusCode.Forbidden, (await scenario.MoveAsync(scenario.Vice, own, "approve", version: ownVersion)).Status);
    }

    [Fact]
    public async Task An_approved_request_is_cancelled_when_the_faculty_confirms_and_holds_until_then()
    {
        using var scenario = await CreateAsync(database);
        var today = await scenario.TodayAsync();
        var form = Form(submit: true);
        (form["startsOn"], form["endsOn"]) = (Date(today.AddDays(3)), Date(today.AddDays(4)));
        var id = await scenario.CreateRequestAsync(form);
        Assert.Equal(HttpStatusCode.Conflict, (await scenario.MoveAsync(scenario.Author, id, "cancel", "Không nghỉ nữa")).Status);
        Assert.Equal(Done, (await scenario.MoveAsync(scenario.Head, id, "approve")).Status);
        Assert.Equal(Done, (await scenario.MoveAsync(scenario.Dean, id, "approve")).Status);

        Assert.Equal(HttpStatusCode.Forbidden, (await scenario.MoveAsync(scenario.Head, id, "cancel", "Không nghỉ nữa")).Status);
        Assert.Equal(HttpStatusCode.BadRequest, (await scenario.MoveAsync(scenario.Author, id, "cancel", "x")).Status);
        Assert.Equal(Done, (await scenario.MoveAsync(scenario.Author, id, "cancel", "Không nghỉ nữa")).Status);
        Assert.Equal(HttpStatusCode.Conflict, (await scenario.MoveAsync(scenario.Author, id, "cancel", "Không nghỉ nữa")).Status);
        var asked = await scenario.ReadAsync(id, scenario.Dean);
        Assert.Equal(("APPROVED", "Không nghỉ nữa"), (asked.GetProperty("status").GetString(), asked.GetProperty("cancelReason").GetString()));
        Assert.True(asked.GetProperty("actions").GetProperty("canSettleCancel").GetBoolean());
        Assert.Equal(1, await CountWaitingAsync(scenario.Dean));
        Assert.Equal(0, await CountWaitingAsync(scenario.Head));
        Assert.Contains("request.cancel_requested", await RequestWorkflowTests.KindsAsync(scenario.Dean, id));

        foreach (var (browser, status) in new[] { (scenario.Author, HttpStatusCode.Forbidden), (scenario.Head, HttpStatusCode.Forbidden),
            (scenario.Secretary, HttpStatusCode.Forbidden), (scenario.Vice, HttpStatusCode.NotFound), (scenario.ForeignDean, HttpStatusCode.NotFound) })
        {
            Assert.Equal(status, (await scenario.MoveAsync(browser, id, "cancel/approve")).Status);
            Assert.Equal(status, (await scenario.MoveAsync(browser, id, "cancel/reject", "Đã xếp người dạy thay")).Status);
        }
        Assert.Equal(Done, (await scenario.MoveAsync(scenario.Dean, id, "cancel/reject", "Đã xếp người dạy thay")).Status);
        Assert.Contains("request.cancel_refused", await RequestWorkflowTests.KindsAsync(scenario.Author, id));
        Assert.Equal(Done, (await scenario.MoveAsync(scenario.Author, id, "cancel", "Không nghỉ nữa")).Status);
        Assert.Equal(Done, (await scenario.MoveAsync(scenario.Dean, id, "cancel/approve")).Status);
        var cancelled = await scenario.ReadAsync(id);
        Assert.Equal("CANCELLED", cancelled.GetProperty("status").GetString());
        Assert.True(cancelled.GetProperty("actions").GetProperty("canCopy").GetBoolean());
        Assert.False((await scenario.ReadAsync(id, scenario.Dean)).GetProperty("actions").GetProperty("canCopy").GetBoolean());
        Assert.Contains("request.cancelled", await RequestWorkflowTests.KindsAsync(scenario.Head, id));
        Assert.Equal(1, (await GetAsync(scenario.Dean, $"{Requests}?status=CANCELLED")).GetProperty("total").GetInt32());
    }

    private async Task MakeOverdueAsync(Guid id)
    {
        await using var command = database.Source.CreateCommand(
            "UPDATE request_steps SET received_at=now() - interval '49 hours' WHERE request_id=@id AND step_no=1");
        command.Parameters.AddWithValue("id", id);
        await command.ExecuteNonQueryAsync(Cancel);
    }

    private static async Task<int> CountWaitingAsync(HttpClient browser)
    {
        var list = await GetAsync(browser, $"{Requests}?waiting=true");
        Assert.Equal(list.GetProperty("total").GetInt32(), list.GetProperty("counts").GetProperty("waiting").GetInt32());
        return list.GetProperty("total").GetInt32();
    }

    private static async Task<(HttpStatusCode Status, string? Detail)> TryDelegateAsync(EOfficeScenario scenario, string covers)
    {
        var today = Date(await scenario.TodayAsync());
        return await WriteAsync(scenario.Dean, Delegations, new { viceDeanId = scenario.ViceId, startsOn = today, endsOn = today, covers });
    }

    /// <summary>The newest delegation is the one just given.</summary>
    private static async Task<Guid> DelegateAsync(EOfficeScenario scenario, string covers)
    {
        Assert.Equal(HttpStatusCode.OK, (await TryDelegateAsync(scenario, covers)).Status);
        var item = (await GetAsync(scenario.Dean, Delegations)).GetProperty("items")[0];
        Assert.Equal(covers, item.GetProperty("covers").GetString());
        return item.GetProperty("id").GetGuid();
    }

    private static async Task<JsonElement[]> ReadRolesAsync(HttpClient browser) =>
        [.. (await GetAsync(browser, "/api/v1/auth/me")).GetProperty("assignments").EnumerateArray()];
}
