using System.Net;
using System.Security.Claims;
using System.Text.Json;
using Fms.Accounts.Services;
using Microsoft.AspNetCore.Http;
using static Fms.Api.Tests.EOfficeScenario;

namespace Fms.Api.Tests;

public sealed class AccessHistoryTests(DatabaseFixture database)
{
    private const string History = "/api/v1/audit-logs";
    private static readonly HashSet<string> Domains = ["example.test"];

    [Fact]
    public async Task Signing_in_and_out_is_recorded_without_tokens()
    {
        RequireDatabase();
        var name = Guid.NewGuid().ToString("N");
        var email = $"{name}@example.test";
        var id = await database.CreateAccountAsync(name, "Lecturer", email: email);
        var decision = await DecideAsync(Identify($"google-{name}", email));
        Assert.Equal((id, null), (decision.Session!.Id, decision.Error));
        using var browser = database.SignIn(id);
        Assert.Equal(HttpStatusCode.NoContent, await DatabaseFixture.WriteAsync(browser, HttpMethod.Post, "/api/v1/auth/logout"));

        var rows = await FindAsync(name, "sign_ins");
        Assert.Equal(["user.signed_out", "user.signed_in"], rows.Select(Action));
        Assert.All(rows, row => Assert.Equal(id, row.GetProperty("person").GetProperty("id").GetGuid()));
        Assert.DoesNotContain($"google-{name}", JsonSerializer.Serialize(await FindAsync(name, "all")), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("BLOCKED", "blocked")]
    [InlineData("NO_ROLE", "access")]
    [InlineData("OTHER_GOOGLE_ACCOUNT", "access")]
    [InlineData("NOT_SCHOOL_ACCOUNT", "sso")]
    public async Task A_refused_sign_in_is_recorded_with_the_email_and_the_reason(string refusal, string error)
    {
        RequireDatabase();
        var name = Guid.NewGuid().ToString("N");
        var email = $"{name}@example.test";
        var id = await database.CreateAccountAsync(name, refusal == "NO_ROLE" ? null : "Lecturer", email: email);
        if (refusal == "OTHER_GOOGLE_ACCOUNT") await DecideAsync(Identify($"first-{name}", email));
        if (refusal == "BLOCKED")
            await database.ReadAsync<Guid>("UPDATE users SET status='BLOCKED',updated_at=now() WHERE id=@id RETURNING id", id);
        var decision = await DecideAsync(Identify($"google-{name}", email, refusal == "NOT_SCHOOL_ACCOUNT" ? "other.test" : "example.test"));
        Assert.Equal((null, error), (decision.Session, decision.Error));

        // Found by the email and with the filters of a new screen, although nobody signed for two of them.
        var row = (await FindAsync(email, "sign_ins", "&source=person"))[0];
        Assert.Equal("user.sign_in_refused", Action(row));
        Assert.Equal((email, refusal), (row.GetProperty("newValue").GetProperty("email").GetString(), row.GetProperty("newValue").GetProperty("refusal").GetString()));
        Assert.Equal(refusal is "BLOCKED" or "NO_ROLE", row.GetProperty("person").ValueKind == JsonValueKind.Object);
        Assert.DoesNotContain(await FindAsync(email, "sign_ins", "&source=system"), item => Action(item) == "user.sign_in_refused");
    }

    [Fact]
    public async Task A_download_tells_who_took_which_file_from_which_record()
    {
        using var scenario = await CreateAsync(database);
        var title = $"Đơn {Guid.NewGuid():N}";
        var id = await scenario.CreateRequestAsync(Form(title: title, submit: true), pdf: ThesisScenario.Pdf());
        var file = await database.ReadAsync<Guid>("SELECT file_id FROM requests WHERE id=@id", id);
        Assert.Equal(HttpStatusCode.OK, await StatusAsync(scenario.Head, $"{Requests}/{id}/file"));
        Assert.Equal(HttpStatusCode.NotFound, await StatusAsync(scenario.ForeignDean, $"{Requests}/{id}/file"));

        var person = await database.ReadAsync<string>("SELECT full_name FROM users WHERE id=@id", scenario.HeadId);
        var row = Assert.Single(await FindAsync(person, "files"));
        Assert.Equal(("file.downloaded", scenario.HeadId, file), (Action(row), row.GetProperty("person").GetProperty("id").GetGuid(), row.GetProperty("recordId").GetGuid()));
        Assert.Equal("PDF, 1 KB", row.GetProperty("recordName").GetString());
        Assert.Equal("requests", row.GetProperty("newValue").GetProperty("recordType").GetString());
        Assert.Empty(row.GetProperty("names").EnumerateObject());
        Assert.DoesNotContain(".pdf", row.GetRawText(), StringComparison.OrdinalIgnoreCase);
        var name = await database.ReadAsync<string>("SELECT file_name FROM files WHERE id=@id", file);
        Assert.Empty(await FindAsync(name, "files"));
        Assert.Empty(await FindAsync(title, "files"));
        Assert.DoesNotContain("file.downloaded", (await FindAsync(title, "all")).Select(Action));
        Assert.Contains("file.downloaded", (await FindAsync(person, "all")).Select(Action));
        Assert.DoesNotContain("file.downloaded", (await FindAsync(title, null)).Select(Action));
    }

    [Fact]
    public async Task A_download_from_a_draft_does_not_tell_the_name_of_the_file()
    {
        using var scenario = await CreateAsync(database);
        var id = await scenario.CreateRequestAsync(Form(), pdf: ThesisScenario.Pdf());
        Assert.Equal(HttpStatusCode.OK, await StatusAsync(scenario.Author, $"{Requests}/{id}/file"));
        var code = (await scenario.ReadAsync(id)).GetProperty("code").GetString()!;
        Assert.Empty(await FindAsync(code, "files"));
        var person = await database.ReadAsync<string>("SELECT full_name FROM users WHERE id=@id", scenario.AuthorId);
        var row = Assert.Single(await FindAsync(person, "files"));
        Assert.Equal(JsonValueKind.Null, row.GetProperty("recordName").ValueKind);
        Assert.Empty(row.GetProperty("names").EnumerateObject());
        Assert.Equal("requests", row.GetProperty("newValue").GetProperty("recordType").GetString());
    }

    [Fact]
    public async Task Files_of_the_other_modules_are_recorded_too()
    {
        var research = await ResearchScenario.CreateAsync(database);
        var output = await research.DeclareAsync();
        await AssertDownloadAsync(research.Author, $"{ResearchScenario.OutputsPath}/{output}/evidence", "research_outputs", output);

        var theses = await ThesisScenario.CreateAsync(database);
        var thesis = await theses.PrepareAsync();
        await AssertDownloadAsync(theses.Supervisor, $"{ThesisScenario.ThesesPath}/{thesis}/draft", "theses", thesis);

        var syllabuses = await SyllabusScenario.CreateAsync(database);
        var syllabus = await syllabuses.CreateDraftAsync();
        await AssertDownloadAsync(syllabuses.Lecturer, $"{SyllabusScenario.SyllabusesPath}/{syllabus}/file", "syllabuses", syllabus);
    }

    [Fact]
    public async Task A_delegation_that_ran_out_is_recorded_once_with_its_last_day()
    {
        using var scenario = await CreateAsync(database);
        var today = await scenario.TodayAsync();
        Assert.Equal(HttpStatusCode.OK, (await WriteAsync(scenario.Dean, Delegations,
            new { viceDeanId = scenario.ViceId, startsOn = Date(today), endsOn = Date(today) })).Status);
        var id = (await GetAsync(scenario.Dean, Delegations)).GetProperty("items")[0].GetProperty("id").GetGuid();
        await GetAsync(database.Admin, History);
        Assert.Equal(["delegation.created"], (await database.ReadHistoryAsync(id)).Select(row => row.Action));

        await database.ReadAsync<Guid>("UPDATE delegations SET starts_on=starts_on-9,ends_on=ends_on-3 WHERE id=@id RETURNING id", id);
        await Task.WhenAll(GetAsync(database.Admin, History), GetAsync(database.Admin, History));
        var rows = await database.ReadHistoryAsync(id);
        Assert.Equal(["delegation.created", "delegation.expired"], rows.Select(row => row.Action));
        Assert.Null(rows[1].UserId);
        Assert.Equal(Date(today.AddDays(-3)), rows[1].New!.Value.GetProperty("endsOn").GetString());
        var name = await database.ReadAsync<string>("SELECT full_name FROM users WHERE id=@id", scenario.ViceId);
        Assert.Equal(["delegation.expired", "delegation.created"], (await FindAsync(name, "delegations", "&source=person")).Select(Action));
    }

    private async Task AssertDownloadAsync(HttpClient browser, string path, string recordType, Guid record)
    {
        Assert.Equal(HttpStatusCode.OK, await StatusAsync(browser, path));
        var rows = (await GetAsync(database.Admin, $"{History}?recordType=files&pageSize=100")).GetProperty("items").EnumerateArray();
        var value = Assert.Single(rows, row => row.GetProperty("newValue").GetProperty("recordId").GetGuid() == record).GetProperty("newValue");
        Assert.Equal(recordType, value.GetProperty("recordType").GetString());
    }

    private async Task<JsonElement[]> FindAsync(string search, string? type, string more = "") =>
        [.. (await GetAsync(database.Admin, $"{History}?search={Uri.EscapeDataString(search)}&recordType={type}{more}"))
            .GetProperty("items").EnumerateArray()];

    private static string? Action(JsonElement row) => row.GetProperty("action").GetString();

    private Task<GoogleSignIn.Decision> DecideAsync(ClaimsPrincipal principal) =>
        GoogleSignIn.DecideAsync(new DefaultHttpContext { RequestServices = database.Services }, principal, Domains);

    private static ClaimsPrincipal Identify(string subject, string email, string domain = "example.test") => new(new ClaimsIdentity(
        [new("sub", subject), new("email", email), new("hd", domain), new("email_verified", "true"), new("name", "Google name")], "test"));

    private void RequireDatabase() => Assert.SkipUnless(database.IsAvailable, "Set FMS_TEST_DB to run the history tests.");
}
