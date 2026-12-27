using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;
using static Fms.Api.Tests.EOfficeScenario;

namespace Fms.Api.Tests;

public sealed partial class ReadableHistoryTests(DatabaseFixture database)
{
    private const string History = "/api/v1/audit-logs";

    [Fact]
    public async Task Every_step_of_a_request_is_found_by_its_code_and_by_its_title()
    {
        using var scenario = await CreateAsync(database);
        var title = $"Đơn {Guid.NewGuid():N}";
        var id = await scenario.CreateRequestAsync(Form(title: title), pdf: ThesisScenario.Pdf());
        var edited = Form(title: title);
        edited["version"] = await scenario.VersionAsync(id);
        Assert.Equal(Done, (await SendAsync(scenario.Author, HttpMethod.Put, $"{Requests}/{id}", edited)).Status);
        Assert.Equal(Done, (await scenario.MoveAsync(scenario.Author, id, "submit")).Status);
        Assert.Equal(Done, (await scenario.MoveAsync(scenario.Head, id, "approve")).Status);
        Assert.Equal(Done, (await scenario.MoveAsync(scenario.Dean, id, "reject", "Thiếu giấy tờ")).Status);
        string[] steps = ["request.rejected", "request.approved", "request.submitted", "request.edited", "request.created"];
        var code = (await scenario.ReadAsync(id)).GetProperty("code").GetString()!;
        Assert.Equal(steps, await FindActionsAsync(code));
        Assert.Equal(steps, await FindActionsAsync(title));
        Assert.Equal(steps, await FindActionsAsync(title, "&recordType=requests"));
        Assert.Empty(await FindActionsAsync(title, "&recordType=theses"));

        var withdrawn = await scenario.CreateRequestAsync(Form(submit: true));
        Assert.Equal(Done, (await scenario.MoveAsync(scenario.Author, withdrawn, "withdraw")).Status);
        code = (await scenario.ReadAsync(withdrawn)).GetProperty("code").GetString()!;
        Assert.Equal(["request.withdrawn", "request.submitted", "request.created"], await FindActionsAsync(code));
    }

    [Fact]
    public async Task Giving_and_ending_a_delegation_are_found_by_the_name_of_the_vice_dean()
    {
        using var scenario = await CreateAsync(database);
        var name = await database.ReadAsync<string>("SELECT full_name FROM users WHERE id=@id", scenario.ViceId);
        await DelegateAsync(scenario);
        var delegation = (await GetAsync(scenario.Dean, Delegations)).GetProperty("items")[0].GetProperty("id").GetGuid();
        Assert.Equal(Done, (await WriteAsync(scenario.Dean, $"{Delegations}/{delegation}/end")).Status);
        Assert.Equal(["delegation.ended", "delegation.created"], await FindActionsAsync(name, "&recordType=delegations"));
    }

    [Fact]
    public async Task An_export_is_recorded_with_the_report_and_the_number_of_rows()
    {
        using var scenario = await CreateAsync(database);
        using var answer = await scenario.Dean.GetAsync("/api/v1/lecturers/export", Cancel);
        Assert.Equal(HttpStatusCode.OK, answer.StatusCode);
        var row = Assert.Single(await database.ReadHistoryAsync(scenario.DeanId));
        Assert.Equal(("report.exported", "report_exports", scenario.DeanId), (row.Action, row.RecordType, row.UserId));
        Assert.Equal("Giảng viên", row.New!.Value.GetProperty("report").GetString());
        Assert.Equal("giang-vien.xlsx", row.New.Value.GetProperty("fileName").GetString());
        Assert.True(row.New.Value.GetProperty("rows").GetInt32() > 0);
    }

    /// <summary>The other tests put ids into names, so this one has a database of its own in which every name is plain.</summary>
    [Fact]
    public async Task No_id_or_hash_reaches_people_in_history_messages_or_exports()
    {
        Assert.SkipUnless(database.IsAvailable, "Set FMS_TEST_DB to run the history tests.");
        await using var separate = new DatabaseFixture();
        await separate.InitializeAsync();
        using var scenario = await CreateAsync(separate);
        var teaching = await TeachingScenario.CreateAsync(separate);
        var theses = await ThesisScenario.CreateAsync(separate);
        await theses.ApproveCouncilAsync();
        await using (var rename = separate.Source.CreateCommand("""
            UPDATE users SET full_name='Người ' || substr(translate(id::text,'-abcdef','123456'),1,6),staff_code='CB' || substr(translate(id::text,'-abcdef','123456'),1,8);
            UPDATE faculties SET name='Khoa ' || substr(translate(id::text,'-abcdef','123456'),1,6),code=NULL;
            UPDATE departments SET name='Bộ môn ' || substr(translate(id::text,'-abcdef','123456'),1,6),code=NULL;
            UPDATE courses SET name='Học phần',code='HP' || substr(translate(id::text,'-abcdef','123456'),1,8);
            UPDATE students SET full_name='Sinh viên',student_code='SV' || substr(translate(id::text,'-abcdef','123456'),1,8);
            """))
            await rename.ExecuteNonQueryAsync(Cancel);
        await scenario.CreateRequestAsync(Form(submit: true), pdf: ThesisScenario.Pdf());
        await DelegateAsync(scenario);
        await ExportWorkbook.OpenAsync(teaching.Dean, $"{TeachingScenario.PlansPath}/{teaching.Plan}/export", "phan-cong-20261.xlsx", "Phân công", 11);

        var history = (await GetAsync(separate.Admin, $"{History}?pageSize=100")).GetProperty("items").EnumerateArray().ToArray();
        Assert.Contains(history, row => row.GetProperty("recordType").GetString() == "theses");
        Assert.All(history.Where(row => row.GetProperty("recordType").GetString() is "theses" or "requests"),
            row => Assert.True(row.GetProperty("valuesHidden").GetBoolean()));
        foreach (var row in history)
        {
            var names = row.GetProperty("names").EnumerateObject().ToDictionary(name => name.Name, name => name.Value.GetString()!);
            AssertReadable(names.Values);
            if (row.GetProperty("recordName").GetString() is { } record) AssertReadable([record]);
            // A class that is gone is still known by the class code in its values.
            else
            {
                Assert.Equal("course_sections", row.GetProperty("recordType").GetString());
                Assert.Contains("\"classCode\"", row.GetProperty("oldValue").ToString() + row.GetProperty("newValue"));
            }
            // Every id in the values has a name, so the screen never has to show the id.
            foreach (Match id in Id().Matches(row.GetProperty("oldValue").ToString() + row.GetProperty("newValue")))
                Assert.True(names.ContainsKey(id.Value), $"{row.GetProperty("action")}: {id.Value}");
        }

        var messages = (await GetAsync(scenario.Head, "/api/v1/notifications")).GetProperty("items").EnumerateArray().ToArray();
        Assert.NotEmpty(messages);
        AssertReadable(messages.Select(message => message.GetProperty("recordName").GetString()));

        var lecturers = await ExportWorkbook.OpenAsync(theses.Dean, "/api/v1/lecturers/export", "giang-vien.xlsx", "Giảng viên", 8);
        var list = await ExportWorkbook.OpenAsync(theses.Dean, $"{ThesisScenario.ThesesPath}/export", "khoa-luan.xlsx", "Khóa luận", 13);
        AssertReadable(lecturers.Rows.Concat(list.Rows).SelectMany(cells => cells.Where(cell => !cell.Contains('@'))));
    }

    private static void AssertReadable(IEnumerable<string?> texts) => Assert.All(texts, text =>
    {
        Assert.NotNull(text);
        Assert.DoesNotMatch(Technical(), text);
    });

    private static async Task DelegateAsync(EOfficeScenario scenario)
    {
        var today = Date(await scenario.TodayAsync());
        var (status, _) = await WriteAsync(scenario.Dean, Delegations, new { viceDeanId = scenario.ViceId, startsOn = today, endsOn = today });
        Assert.Equal(HttpStatusCode.OK, status);
    }

    private async Task<string?[]> FindActionsAsync(string search, string more = "") =>
        [.. (await GetAsync(database.Admin, $"{History}?search={Uri.EscapeDataString(search)}{more}")).GetProperty("items").EnumerateArray()
            .Select(row => row.GetProperty("action").GetString())];

    [GeneratedRegex("[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}")]
    private static partial Regex Id();

    /// <summary>An id, or a hash of any usual length.</summary>
    [GeneratedRegex("[0-9a-fA-F]{8}-[0-9a-fA-F]{4}|[0-9a-fA-F]{32,}")]
    private static partial Regex Technical();
}
