using System.Net;
using System.Text.Json;
using static Fms.Api.Tests.EOfficeScenario;

namespace Fms.Api.Tests;

public sealed class RequestPermissionTests(DatabaseFixture database)
{
    [Fact]
    public async Task Every_endpoint_requires_sign_in_and_writes_require_the_app_header()
    {
        using var scenario = await CreateAsync(database);
        using var guest = database.CreateBrowser();
        var id = await scenario.CreateRequestAsync();
        var semester = Guid.NewGuid();
        var version = await scenario.VersionAsync(id);
        foreach (var path in new[] { Requests, $"{Requests}/{id}", $"{Requests}/{id}/file", $"{Requests}/departments",
            $"{Requests}/class-options?semesterId={semester}", $"{Requests}/absence", $"{Requests}/students", Delegations })
            Assert.Equal(HttpStatusCode.Unauthorized, await StatusAsync(guest, path));

        foreach (var (method, path) in new[] { (HttpMethod.Post, Requests), (HttpMethod.Put, $"{Requests}/{id}") })
        {
            Assert.Equal(HttpStatusCode.Unauthorized, await DatabaseFixture.WriteAsync(guest, method, path));
            Assert.Equal(HttpStatusCode.BadRequest, (await SendAsync(scenario.Author, method, path, Form(), includeHeader: false)).Status);
        }
        foreach (var action in new[] { "submit", "withdraw", "approve", "reject", "cancel", "cancel/approve", "cancel/reject" })
        {
            var path = $"{Requests}/{id}/{action}";
            Assert.Equal(HttpStatusCode.Unauthorized, await DatabaseFixture.WriteAsync(guest, HttpMethod.Post, path, new { version }));
            Assert.Equal(HttpStatusCode.BadRequest, (await WriteAsync(scenario.Author, path, new { version }, false)).Status);
        }
        var delegation = new { viceDeanId = scenario.ViceId, startsOn = "2026-12-26", endsOn = "2026-12-26" };
        Assert.Equal(HttpStatusCode.Unauthorized, await DatabaseFixture.WriteAsync(guest, HttpMethod.Post, Delegations, delegation));
        Assert.Equal(HttpStatusCode.BadRequest, (await WriteAsync(scenario.Dean, Delegations, delegation, false)).Status);
        Assert.Equal(HttpStatusCode.Unauthorized, await DatabaseFixture.WriteAsync(guest, HttpMethod.Post, $"{Delegations}/{id}/end"));
        Assert.Equal(HttpStatusCode.BadRequest, (await WriteAsync(scenario.Dean, $"{Delegations}/{id}/end", includeHeader: false)).Status);
    }

    [Fact]
    public async Task Drafts_and_files_follow_scope_in_every_role()
    {
        using var scenario = await CreateAsync(database);
        var id = await scenario.CreateRequestAsync(pdf: ThesisScenario.Pdf());
        var browsers = new[] { scenario.Author, scenario.Head, scenario.OtherHead, scenario.Dean,
            scenario.ForeignDean, scenario.Vice, scenario.Secretary };
        foreach (var browser in browsers)
        {
            var status = browser == scenario.Author ? HttpStatusCode.OK : HttpStatusCode.NotFound;
            Assert.Equal(status, await StatusAsync(browser, $"{Requests}/{id}"));
            Assert.Equal(status, await StatusAsync(browser, $"{Requests}/{id}/file"));
        }

        Assert.Equal(Done, (await scenario.MoveAsync(scenario.Author, id, "submit")).Status);
        foreach (var path in new[] { Requests, $"{Requests}/{id}", $"{Requests}/{id}/file", $"{Requests}/departments", $"{Requests}/students", Delegations })
            Assert.Equal(HttpStatusCode.Forbidden, await StatusAsync(scenario.Admin, path));
        foreach (var browser in browsers)
        {
            var visible = browser != scenario.OtherHead && browser != scenario.ForeignDean && browser != scenario.Vice;
            using var file = await browser.GetAsync($"{Requests}/{id}/file", Cancel);
            Assert.Equal(visible ? HttpStatusCode.OK : HttpStatusCode.NotFound, file.StatusCode);
            Assert.True(file.Headers.CacheControl?.NoStore);
            var list = await GetAsync(browser, $"{Requests}?facultyId={scenario.Faculty}");
            Assert.Equal(visible ? 1 : 0, list.GetProperty("total").GetInt32());
            var departments = await StatusAsync(browser, $"{Requests}/departments");
            Assert.Equal(browser == scenario.Author || browser == scenario.Vice ? HttpStatusCode.Forbidden : HttpStatusCode.OK, departments);
            Assert.Equal(browser == scenario.Secretary ? HttpStatusCode.OK : HttpStatusCode.Forbidden,
                await StatusAsync(browser, $"{Requests}/students"));
        }
    }

    [Fact]
    public async Task Pending_writes_enforce_roles_scope_and_the_current_step()
    {
        using var scenario = await CreateAsync(database);
        var id = await scenario.CreateRequestAsync(Form(submit: true));
        var version = await scenario.VersionAsync(id);
        var today = Date(await scenario.TodayAsync());
        Assert.Equal(HttpStatusCode.OK, (await WriteAsync(scenario.Dean, Delegations,
            new { viceDeanId = scenario.ViceId, startsOn = today, endsOn = today })).Status);

        foreach (var browser in new[] { scenario.Head, scenario.Dean, scenario.Vice, scenario.Secretary, scenario.Admin,
            scenario.OtherHead, scenario.ForeignDean })
        {
            var expected = browser == scenario.OtherHead || browser == scenario.ForeignDean
                ? HttpStatusCode.NotFound : HttpStatusCode.Forbidden;
            Assert.Equal(expected, (await scenario.MoveAsync(browser, id, "submit", version: version)).Status);
            Assert.Equal(expected, (await scenario.MoveAsync(browser, id, "withdraw", version: version)).Status);
            if (browser != scenario.Head)
            {
                Assert.Equal(expected, (await scenario.MoveAsync(browser, id, "approve", version: version)).Status);
                Assert.Equal(expected, (await scenario.MoveAsync(browser, id, "reject", "Cần xem lại", version)).Status);
            }
            if (browser != scenario.Secretary)
            {
                var fields = Form();
                fields["version"] = version;
                Assert.Equal(browser == scenario.ForeignDean ? HttpStatusCode.Forbidden : expected,
                    (await SendAsync(browser, HttpMethod.Put, $"{Requests}/{id}", fields)).Status);
            }
        }

        Assert.Equal(Done, (await scenario.MoveAsync(scenario.Head, id, "approve")).Status);
        Assert.Equal(HttpStatusCode.Forbidden, (await scenario.MoveAsync(scenario.Head, id, "reject", "Cần xem lại")).Status);
        Assert.Equal(Done, (await scenario.MoveAsync(scenario.Vice, id, "reject", "Cần xem lại")).Status);
    }

    [Fact]
    public async Task An_author_only_reads_the_own_request_while_working_as_dean_and_not_at_all_as_Admin_IT()
    {
        using var scenario = await CreateAsync(database);
        var id = await scenario.CreateRequestAsync(Form(submit: true));
        var assignment = await database.AddAssignmentAsync(scenario.AuthorId, "Dean", scenario.Faculty);
        await LecturerScenario.SwitchAsync(scenario.Author, assignment);
        var detail = await scenario.ReadAsync(id);
        Assert.All(detail.GetProperty("actions").EnumerateObject(), action => Assert.False(action.Value.GetBoolean()));
        var fields = Form();
        fields["version"] = detail.GetProperty("version").GetString()!;
        Assert.Equal(HttpStatusCode.Forbidden, (await SendAsync(scenario.Author, HttpMethod.Put, $"{Requests}/{id}", fields)).Status);
        Assert.Equal(HttpStatusCode.Forbidden, (await scenario.MoveAsync(scenario.Author, id, "withdraw")).Status);
        await LecturerScenario.SwitchAsync(scenario.Author, await database.AddAssignmentAsync(scenario.AuthorId, "Admin"));
        foreach (var path in new[] { Requests, $"{Requests}/{id}" })
            Assert.Equal(HttpStatusCode.Forbidden, await StatusAsync(scenario.Author, path));
    }

    [Fact]
    public async Task Somebody_without_the_right_is_refused_before_the_version_or_the_form_is_read()
    {
        using var scenario = await CreateAsync(database);
        var id = await scenario.CreateRequestAsync(Form(submit: true));
        const string old = "2026-01-01T00:00:00Z";
        foreach (var action in new[] { "submit", "withdraw", "approve", "reject" })
            Assert.Equal(HttpStatusCode.Forbidden, (await scenario.MoveAsync(scenario.Admin, id, action, "Cần xem lại", old)).Status);
        Assert.Equal(HttpStatusCode.Forbidden, (await scenario.MoveAsync(scenario.Author, id, "approve", version: old)).Status);
        Assert.Equal(HttpStatusCode.Forbidden, (await scenario.MoveAsync(scenario.Head, id, "withdraw", version: old)).Status);
        Assert.Equal(HttpStatusCode.Conflict, (await scenario.MoveAsync(scenario.Head, id, "approve", version: old)).Status);
        foreach (var browser in new[] { scenario.Admin, scenario.Dean })
            Assert.Equal(HttpStatusCode.Forbidden, await DatabaseFixture.WriteAsync(browser, HttpMethod.Put, $"{Requests}/{id}", new { version = old }));
    }

    [Fact]
    public async Task The_history_tells_that_a_draft_was_written_but_not_what_it_says()
    {
        using var scenario = await CreateAsync(database);
        const string secret = "Chuyện riêng chưa gửi";
        var id = await scenario.CreateRequestAsync(Form(title: secret));
        var form = Form(title: secret + " lần hai");
        form["version"] = await scenario.VersionAsync(id);
        Assert.Equal(Done, (await SendAsync(scenario.Author, HttpMethod.Put, $"{Requests}/{id}", form)).Status);
        var rows = await ReadHistoryRowsAsync();
        Assert.Equal(["request.edited", "request.created"], rows.Select(row => row.GetProperty("action").GetString()));
        Assert.All(rows, row =>
        {
            Assert.DoesNotContain(secret, row.ToString(), StringComparison.Ordinal);
            Assert.StartsWith("Đơn chưa gửi (DT-", row.GetProperty("recordName").GetString(), StringComparison.Ordinal);
            Assert.False(string.IsNullOrEmpty(row.GetProperty("at").GetString()));
        });

        form["title"] = "Đơn đã gửi";
        form["submit"] = "true";
        form["version"] = await scenario.VersionAsync(id);
        Assert.Equal(Done, (await SendAsync(scenario.Author, HttpMethod.Put, $"{Requests}/{id}", form)).Status);
        rows = await ReadHistoryRowsAsync();
        Assert.All(rows, row => Assert.DoesNotContain(secret, row.ToString(), StringComparison.Ordinal));
        Assert.All(rows, row => Assert.True(row.GetProperty("valuesHidden").GetBoolean()));
        Assert.StartsWith("Đơn đã gửi (DT-", rows[0].GetProperty("recordName").GetString(), StringComparison.Ordinal);

        async Task<JsonElement[]> ReadHistoryRowsAsync() =>
            [.. (await GetAsync(scenario.Admin, "/api/v1/audit-logs?recordType=requests&pageSize=100")).GetProperty("items").EnumerateArray()
                .Where(row => row.GetProperty("recordId").GetGuid() == id)];
    }

    [Fact]
    public async Task Somebody_who_became_dean_cannot_send_an_old_draft()
    {
        using var scenario = await CreateAsync(database);
        var id = await scenario.CreateRequestAsync();
        await LecturerScenario.SwitchAsync(scenario.Author, await database.ReadAsync<Guid>(
            "SELECT id FROM assignments WHERE user_id=@id", scenario.AuthorId));
        await database.AddAssignmentAsync(scenario.AuthorId, "Dean", scenario.Faculty);
        Assert.Equal((HttpStatusCode.Forbidden, "Trưởng khoa chưa tạo đơn trên FMS được."),
            await scenario.MoveAsync(scenario.Author, id, "submit"));
    }

    [Fact]
    public async Task An_author_who_became_the_department_head_cannot_decide_the_own_request()
    {
        using var scenario = await CreateAsync(database);
        var id = await scenario.CreateRequestAsync(Form(submit: true));
        var head = await database.AddAssignmentAsync(scenario.AuthorId, "DepartmentHead", scenario.Faculty, scenario.Department);
        await LecturerScenario.SwitchAsync(scenario.Author, head);
        Assert.Equal((HttpStatusCode.Forbidden, "Bạn là người tạo đơn nên người khác phải duyệt."),
            await scenario.MoveAsync(scenario.Author, id, "approve"));
    }

    [Fact]
    public async Task Creating_and_editing_follow_active_roles_and_faculty()
    {
        using var scenario = await CreateAsync(database);
        foreach (var browser in new[] { scenario.Admin, scenario.Dean })
            Assert.Equal(HttpStatusCode.Forbidden, (await SendAsync(browser, HttpMethod.Post, Requests, Form())).Status);

        var (dualDean, secondaryRole) = await scenario.AddPersonAsync("Lecturer", membership: scenario.Department);
        await database.AddAssignmentAsync(dualDean, "Dean", scenario.Faculty);
        Assert.Equal(HttpStatusCode.Forbidden, (await SendAsync(secondaryRole, HttpMethod.Post, Requests, Form())).Status);
        var (_, noDepartment) = await scenario.AddPersonAsync("Lecturer");
        Assert.Equal(HttpStatusCode.Conflict, (await SendAsync(noDepartment, HttpMethod.Post, Requests, Form())).Status);
        var (_, mismatched) = await scenario.AddPersonAsync("Lecturer", membership: database.OtherDepartment);
        Assert.Equal(HttpStatusCode.Conflict, (await SendAsync(mismatched, HttpMethod.Post, Requests, Form())).Status);

        var referral = Form("REFERRAL");
        referral["studentId"] = (await scenario.AddStudentAsync()).ToString();
        Assert.Equal(HttpStatusCode.BadRequest, (await SendAsync(scenario.Author, HttpMethod.Post, Requests, referral)).Status);
        var id = await scenario.CreateRequestAsync(referral, scenario.Secretary);
        var (_, secondSecretary) = await scenario.AddPersonAsync("Secretary");
        var colleagueActions = (await scenario.ReadAsync(id, secondSecretary)).GetProperty("actions");
        Assert.True(colleagueActions.GetProperty("canEdit").GetBoolean());
        Assert.False(colleagueActions.GetProperty("canSubmit").GetBoolean());
        Assert.Equal(HttpStatusCode.Forbidden, await StatusAsync(scenario.Admin, $"{Requests}/{id}"));
        Assert.Equal(JsonValueKind.Null, (await scenario.ReadAsync(id, scenario.Secretary)).GetProperty("department").ValueKind);
        Assert.Equal(Done, (await scenario.MoveAsync(scenario.Secretary, id, "submit", version: await scenario.VersionAsync(id, scenario.Secretary))).Status);
        Assert.Equal(Done, (await scenario.MoveAsync(scenario.Dean, id, "approve", version: await scenario.VersionAsync(id, scenario.Secretary))).Status);
    }
}
