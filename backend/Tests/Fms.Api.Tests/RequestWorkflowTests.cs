using System.Net;
using System.Text.Json;
using Fms.Testing;
using static Fms.Api.Tests.EOfficeScenario;

namespace Fms.Api.Tests;

public sealed class RequestWorkflowTests(DatabaseFixture database)
{
    [Fact]
    public async Task Editing_a_waiting_request_notifies_the_author_dean_and_current_delegate_once()
    {
        using var scenario = await CreateAsync(database);
        var id = await scenario.CreateRequestAsync(Form(submit: true), scenario.Head);
        var today = Date(await scenario.TodayAsync());
        Assert.Equal(HttpStatusCode.OK, (await WriteAsync(scenario.Dean, Delegations,
            new { viceDeanId = scenario.ViceId, startsOn = today, endsOn = today })).Status);
        var fields = Form(title: "Đơn đã sửa");
        fields["version"] = await scenario.VersionAsync(id, scenario.Head);
        Assert.Equal(Done, (await SendAsync(scenario.Secretary, HttpMethod.Put, $"{Requests}/{id}", fields)).Status);
        Assert.Single(await KindsAsync(scenario.Head, id), kind => kind == "request.edited");
        foreach (var browser in new[] { scenario.Dean, scenario.Vice })
            Assert.Equal("request.waiting_edited", Assert.Single(await KindsAsync(browser, id), kind => kind!.EndsWith("edited", StringComparison.Ordinal)));
        Assert.DoesNotContain(await KindsAsync(scenario.Secretary, id), kind => kind!.EndsWith("edited", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Two_steps_keep_the_pending_edit_time_and_conflict_on_simultaneous_decisions()
    {
        using var scenario = await CreateAsync(database);
        var id = await scenario.CreateRequestAsync(Form(submit: true), pdf: ThesisScenario.Pdf());
        var original = await scenario.ReadAsync(id);
        var time = original.GetProperty("current").GetProperty("receivedAt");
        Assert.Equal("DepartmentHead", original.GetProperty("current").GetProperty("role").GetString());
        Assert.False(original.GetProperty("actions").GetProperty("canDecide").GetBoolean());
        Assert.Equal(HttpStatusCode.Forbidden, (await scenario.MoveAsync(scenario.Author, id, "approve")).Status);
        Assert.Equal(HttpStatusCode.Forbidden, (await scenario.MoveAsync(scenario.Dean, id, "approve")).Status);

        var fields = Form("PURCHASE", submit: true, title: "Đơn đã sửa");
        fields["version"] = await scenario.VersionAsync(id);
        Assert.Equal(Done, (await SendAsync(scenario.Secretary, HttpMethod.Put, $"{Requests}/{id}", fields)).Status);
        Assert.Equal(HttpStatusCode.Conflict, (await SendAsync(scenario.Secretary, HttpMethod.Put, $"{Requests}/{id}", fields)).Status);
        var edited = await scenario.ReadAsync(id);
        Assert.Equal("LEAVE", edited.GetProperty("kind").GetString());
        Assert.Equal(time.GetDateTime(), edited.GetProperty("current").GetProperty("receivedAt").GetDateTime());

        var version = await scenario.VersionAsync(id);
        var decisions = await Task.WhenAll(scenario.MoveAsync(scenario.Head, id, "approve", version: version),
            scenario.MoveAsync(scenario.Head, id, "approve", version: version));
        Assert.Equal(new[] { Done, HttpStatusCode.Conflict }, decisions.Select(decision => decision.Status).Order());
        Assert.Equal(HttpStatusCode.Conflict, (await scenario.MoveAsync(scenario.Author, id, "withdraw")).Status);
        Assert.Equal(HttpStatusCode.BadRequest, (await scenario.MoveAsync(scenario.Dean, id, "reject", "x")).Status);
        Assert.Equal(Done, (await scenario.MoveAsync(scenario.Dean, id, "reject", "Cần sửa nội dung")).Status);
        var rejected = await scenario.ReadAsync(id);
        Assert.Equal("REJECTED", rejected.GetProperty("status").GetString());
        Assert.Equal(JsonValueKind.Null, rejected.GetProperty("current").ValueKind);
        Assert.Equal("Cần sửa nội dung", rejected.GetProperty("steps")[1].GetProperty("reason").GetString());
        Assert.False(rejected.GetProperty("steps")[1].TryGetProperty("decidedIp", out _));
        var history = await database.ReadHistoryAsync(id);
        Assert.Equal(new[] { "request.created", "request.submitted", "request.edited", "request.approved", "request.rejected" }.Order(),
            history.Select(row => row.Action).Order());
        Assert.Equal(2, history.Single(row => row.Action == "request.rejected").New!.Value.GetProperty("stepNo").GetInt32());
        Assert.False(history.Single(row => row.Action == "request.approved").Old!.Value.TryGetProperty("stepNo", out _));
        Assert.Equal(ApiFactory.CallerAddress, history.Single(row => row.Action == "request.rejected").Address);
        Assert.Equal(ApiFactory.CallerAddress.ToString(), await database.ReadAsync<string>(
            "SELECT host(decided_ip) FROM request_steps WHERE request_id=@id AND step_no=2", id));
        Assert.Contains("request.forwarded", await KindsAsync(scenario.Author, id));
        Assert.Contains("request.edited", await KindsAsync(scenario.Author, id));
        Assert.Contains("request.rejected", await KindsAsync(scenario.Head, id));
        Assert.Contains("request.waiting", await KindsAsync(scenario.Dean, id));
        Assert.DoesNotContain("request.rejected", await KindsAsync(scenario.Dean, id));
    }

    [Fact]
    public async Task A_draft_can_be_edited_and_sent_at_once_and_a_decided_or_closed_request_never_changes()
    {
        using var scenario = await CreateAsync(database);
        var withdrawn = await scenario.CreateRequestAsync();
        Assert.Equal(Done, (await scenario.MoveAsync(scenario.Author, withdrawn, "withdraw")).Status);
        await AssertClosedAsync(scenario, withdrawn);

        var id = await scenario.CreateRequestAsync();
        Assert.Equal(Done, await EditAsync(scenario, id));
        Assert.Equal("PENDING", (await scenario.ReadAsync(id)).GetProperty("status").GetString());
        Assert.Equal(Done, (await scenario.MoveAsync(scenario.Head, id, "approve")).Status);
        await AssertClosedAsync(scenario, id);
        Assert.Equal(Done, (await scenario.MoveAsync(scenario.Dean, id, "approve")).Status);
        await AssertClosedAsync(scenario, id);
        Assert.Equal(HttpStatusCode.Conflict, (await scenario.MoveAsync(scenario.Dean, id, "reject", "Cần xem lại")).Status);
    }

    private static async Task AssertClosedAsync(EOfficeScenario scenario, Guid id)
    {
        Assert.Equal(HttpStatusCode.Conflict, await EditAsync(scenario, id));
        Assert.Equal(HttpStatusCode.Conflict, (await scenario.MoveAsync(scenario.Author, id, "submit")).Status);
        Assert.Equal(HttpStatusCode.Conflict, (await scenario.MoveAsync(scenario.Author, id, "withdraw")).Status);
    }

    private static async Task<HttpStatusCode> EditAsync(EOfficeScenario scenario, Guid id)
    {
        var fields = Form(submit: true);
        fields["version"] = await scenario.VersionAsync(id);
        return (await SendAsync(scenario.Author, HttpMethod.Put, $"{Requests}/{id}", fields)).Status;
    }

    [Fact]
    public async Task Head_goes_straight_to_dean_in_both_roles()
    {
        using var scenario = await CreateAsync(database);
        var headRequest = await scenario.CreateRequestAsync(Form(submit: true), scenario.Head);
        Assert.Single((await scenario.ReadAsync(headRequest, scenario.Head)).GetProperty("steps").EnumerateArray());
        await database.AddAssignmentAsync(scenario.AuthorId, "DepartmentHead", scenario.Faculty, scenario.Department);
        var second = await scenario.CreateRequestAsync(Form(submit: true));
        Assert.Equal("Dean", Assert.Single((await scenario.ReadAsync(second)).GetProperty("steps").EnumerateArray()).GetProperty("role").GetString());
        Assert.Equal(Done, (await scenario.MoveAsync(scenario.Dean, second, "approve")).Status);
        Assert.Contains("request.approved", await KindsAsync(scenario.Author, second));
    }

    [Fact]
    public async Task Somebody_who_is_head_and_dean_decides_both_steps_one_after_the_other()
    {
        using var scenario = await CreateAsync(database);
        var id = await scenario.CreateRequestAsync(Form(submit: true));
        var head = await database.ReadAsync<Guid>("SELECT id FROM assignments WHERE user_id=@id", scenario.HeadId);
        var dean = await database.AddAssignmentAsync(scenario.HeadId, "Dean", scenario.Faculty);
        await LecturerScenario.SwitchAsync(scenario.Head, head);
        Assert.Equal(Done, (await scenario.MoveAsync(scenario.Head, id, "approve")).Status);
        Assert.Equal("PENDING", (await scenario.ReadAsync(id)).GetProperty("status").GetString());
        Assert.Equal(HttpStatusCode.Forbidden, (await scenario.MoveAsync(scenario.Head, id, "approve")).Status);
        await LecturerScenario.SwitchAsync(scenario.Head, dean);
        Assert.Equal(Done, (await scenario.MoveAsync(scenario.Head, id, "approve")).Status);

        var request = await scenario.ReadAsync(id);
        Assert.Equal("APPROVED", request.GetProperty("status").GetString());
        Assert.Equal(new[] { "DepartmentHead", "Dean" }, request.GetProperty("steps").EnumerateArray().Select(step => step.GetProperty("role").GetString()));
        Assert.All(request.GetProperty("steps").EnumerateArray(), step => Assert.Equal("APPROVED", step.GetProperty("result").GetString()));
        var approvals = (await database.ReadHistoryAsync(id)).Where(row => row.Action == "request.approved");
        Assert.Equal([1, 2], approvals.Select(row => row.New!.Value.GetProperty("stepNo").GetInt32()).Order());
    }

    [Fact]
    public async Task Missing_approvers_leave_the_draft_untouched_and_author_can_withdraw()
    {
        using var scenario = await CreateAsync(database, approvers: false);
        var id = await scenario.CreateRequestAsync();
        var version = await scenario.VersionAsync(id);
        Assert.Contains("Trưởng Bộ môn", (await scenario.MoveAsync(scenario.Author, id, "submit")).Detail);
        await scenario.AddPersonAsync("DepartmentHead", scenario.Department);
        Assert.Contains("Trưởng khoa", (await scenario.MoveAsync(scenario.Author, id, "submit")).Detail);
        Assert.Equal(version, await scenario.VersionAsync(id));
        Assert.Equal(Done, (await scenario.MoveAsync(scenario.Author, id, "withdraw")).Status);
        Assert.Equal(HttpStatusCode.Forbidden, await StatusAsync(scenario.Admin, $"{Requests}/{id}"));
        var history = await database.ReadHistoryAsync(id);
        Assert.Equal(["request.created", "request.withdrawn"], history.Select(row => row.Action));
    }

    [Fact]
    public async Task Withdrawal_tells_everybody_who_could_decide()
    {
        using var scenario = await CreateAsync(database);
        var id = await scenario.CreateRequestAsync(Form(submit: true));
        var (_, laterHead) = await scenario.AddPersonAsync("DepartmentHead", scenario.Department);
        Assert.Equal(Done, (await scenario.MoveAsync(scenario.Author, id, "withdraw")).Status);
        Assert.Contains("request.withdrawn", await KindsAsync(scenario.Head, id));
        Assert.Equal(["request.withdrawn"], await KindsAsync(laterHead, id));
        Assert.Empty(await KindsAsync(scenario.Dean, id));
        Assert.Equal("WITHDRAWN", (await scenario.ReadAsync(id, scenario.Dean)).GetProperty("status").GetString());
    }

    internal static async Task<string?[]> KindsAsync(HttpClient browser, Guid id) =>
        (await GetAsync(browser, "/api/v1/notifications")).GetProperty("items").EnumerateArray()
            .Where(row => row.GetProperty("recordId").GetGuid() == id).Select(row => row.GetProperty("kind").GetString()).ToArray();
}
