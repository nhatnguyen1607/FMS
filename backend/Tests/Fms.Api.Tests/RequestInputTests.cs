using System.Net;
using System.Text.Json;
using static Fms.Api.Tests.EOfficeScenario;

namespace Fms.Api.Tests;

public sealed class RequestInputTests(DatabaseFixture database)
{
    [Theory]
    [InlineData("LEAVE", "title", "x")]
    [InlineData("LEAVE", "content", " ")]
    [InlineData("LEAVE", "startsOn", "")]
    [InlineData("LEAVE", "endsOn", "20/12/2026")]
    [InlineData("TRAVEL", "endsOn", "2026-12-19")]
    [InlineData("PURCHASE", "amount", "0")]
    [InlineData("PURCHASE", "amount", "10.5")]
    [InlineData("PURCHASE", "amount", "1000000000000")]
    [InlineData("REFERRAL", "studentId", "invalid")]
    [InlineData("REFERRAL", "endsOn", "")]
    public async Task Wrong_fields_return_bad_request(string kind, string field, string value)
    {
        using var scenario = await CreateAsync(database);
        var form = Form(kind);
        form["amount"] = "10";
        form["studentId"] = (await scenario.AddStudentAsync()).ToString();
        form[field] = value;
        var browser = kind == "REFERRAL" ? scenario.Secretary : scenario.Author;
        Assert.Equal(HttpStatusCode.BadRequest, (await SendAsync(browser, HttpMethod.Post, Requests, form)).Status);
    }

    [Fact]
    public async Task Fields_follow_the_kind_and_files_can_be_removed()
    {
        using var scenario = await CreateAsync(database);
        var purchase = Form("PURCHASE");
        purchase["amount"] = "999999999999";
        purchase["startsOn"] = "ignored";
        purchase["studentId"] = "ignored";
        var id = await scenario.CreateRequestAsync(purchase, pdf: ThesisScenario.Pdf());
        var detail = await scenario.ReadAsync(id);
        Assert.Equal(999999999999L, detail.GetProperty("amount").GetInt64());
        Assert.Equal(JsonValueKind.Null, detail.GetProperty("startsOn").ValueKind);
        Assert.Equal(JsonValueKind.Null, detail.GetProperty("student").ValueKind);
        purchase["removeFile"] = "true";
        purchase["version"] = await scenario.VersionAsync(id);
        Assert.Equal(Done, (await SendAsync(scenario.Author, HttpMethod.Put, $"{Requests}/{id}", purchase)).Status);
        Assert.Equal(HttpStatusCode.NotFound, await StatusAsync(scenario.Author, $"{Requests}/{id}/file"));

        var travel = Form("TRAVEL");
        travel["amount"] = "ignored";
        id = await scenario.CreateRequestAsync(travel);
        detail = await scenario.ReadAsync(id);
        Assert.Equal("2026-12-20", detail.GetProperty("startsOn").GetString());
        Assert.Equal(JsonValueKind.Null, detail.GetProperty("amount").ValueKind);

        var referral = Form("REFERRAL");
        referral.Remove("startsOn");
        referral.Remove("endsOn");
        referral["studentId"] = (await scenario.AddStudentAsync(database.OtherFaculty)).ToString();
        Assert.Equal(HttpStatusCode.BadRequest, (await SendAsync(scenario.Secretary, HttpMethod.Post, Requests, referral)).Status);
        var student = await scenario.AddStudentAsync();
        referral["studentId"] = student.ToString();
        id = await scenario.CreateRequestAsync(referral, scenario.Secretary);
        detail = await scenario.ReadAsync(id, scenario.Secretary);
        Assert.Equal(student, detail.GetProperty("student").GetProperty("id").GetGuid());
        Assert.Equal(JsonValueKind.Null, detail.GetProperty("endsOn").ValueKind);
        Assert.Contains((await GetAsync(scenario.Secretary, $"{Requests}/students?search=THỰC")).EnumerateArray(),
            item => item.GetProperty("id").GetGuid() == student);
        Assert.Equal(HttpStatusCode.BadRequest, (await SendAsync(scenario.Author, HttpMethod.Post, Requests, Form(), [1, 2, 3])).Status);
    }

    [Theory]
    [InlineData("EXPELLED")]
    [InlineData("GRADUATED")]
    public async Task A_student_who_left_the_school_gets_no_new_letter_but_old_letters_stay(string status)
    {
        const string left = "Sinh viên đã bị buộc thôi học hoặc đã tốt nghiệp nên không lập giấy giới thiệu được.";
        var scenario = await CreateAsync(database);
        var student = await scenario.AddStudentAsync();
        var letter = Form("REFERRAL");
        letter["studentId"] = student.ToString();
        var sent = await scenario.CreateRequestAsync(letter, scenario.Secretary);
        Assert.Equal(HttpStatusCode.NoContent, (await scenario.MoveAsync(scenario.Secretary, sent, "submit", version: await scenario.VersionAsync(sent, scenario.Secretary))).Status);
        var draft = await scenario.CreateRequestAsync(letter, scenario.Secretary);
        await database.LeaveSchoolAsync(student, status);

        Assert.DoesNotContain((await GetAsync(scenario.Secretary, $"{Requests}/students?search=THỰC")).EnumerateArray(),
            item => item.GetProperty("id").GetGuid() == student);
        var (refused, problem) = await SendAsync(scenario.Secretary, HttpMethod.Post, Requests, letter);
        Assert.Equal((HttpStatusCode.Conflict, left), (refused, problem!.Value.GetProperty("detail").GetString()));
        Assert.Equal((HttpStatusCode.Conflict, left), await scenario.MoveAsync(scenario.Secretary, draft, "submit", version: await scenario.VersionAsync(draft, scenario.Secretary)));
        foreach (var id in new[] { sent, draft })
            Assert.Equal(student, (await scenario.ReadAsync(id, scenario.Secretary)).GetProperty("student").GetProperty("id").GetGuid());
        Assert.Equal(student, (await scenario.ReadAsync(sent, scenario.Dean)).GetProperty("student").GetProperty("id").GetGuid());
    }
}
