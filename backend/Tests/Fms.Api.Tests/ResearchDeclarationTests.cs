using System.Net;
using System.Text;
using static Fms.Api.Tests.ResearchScenario;

namespace Fms.Api.Tests;

public sealed class ResearchDeclarationTests(DatabaseFixture database)
{
    [Fact]
    public async Task A_returned_output_is_corrected_and_checked_again()
    {
        var scenario = await CreateAsync(database);
        var title = scenario.NewTitle();
        var output = await scenario.DeclareAsync(title);
        Assert.Equal(HttpStatusCode.BadRequest, (await scenario.ReviewAsync(scenario.Secretary, output, "return", " ")).Status);
        Assert.Equal(Done, await scenario.ReviewAsync(scenario.Secretary, output, "return", "Thiếu trang bìa"));
        var returned = await scenario.ReadAsync(output, scenario.Author);
        Assert.Equal("REJECTED", returned.GetProperty("output").GetProperty("status").GetString());
        Assert.Equal("Thiếu trang bìa", returned.GetProperty("review").GetProperty("note").GetString());

        Assert.Equal(HttpStatusCode.NoContent, await scenario.EditAsync(output, Declaration(title)));
        Assert.Equal(Done, await scenario.ReviewAsync(scenario.Secretary, output, "verify"));
        Assert.Equal(HttpStatusCode.Conflict, await scenario.EditAsync(output, Declaration(title)));
        Assert.Equal(HttpStatusCode.Conflict, (await scenario.ReviewAsync(scenario.Secretary, output, "return", "Xem lại")).Status);
        Assert.Equal(Done, await scenario.ReviewAsync(scenario.ResearchViceDean, output, "return", "Sai loại công trình"));
        Assert.Equal(HttpStatusCode.NoContent, await scenario.EditAsync(output, Declaration(title, category: "DOMESTIC")));

        Assert.Equal(["research.declared", "research.returned", "research.edited", "research.verified", "research.returned", "research.edited"],
            (await database.ReadHistoryAsync(output)).Select(row => row.Action));
    }

    [Fact]
    public async Task An_approved_output_can_be_returned_with_a_reason()
    {
        var scenario = await CreateAsync(database);
        var output = await scenario.ApproveNewAsync();
        Assert.Equal(HttpStatusCode.Conflict, (await JoinAsync(scenario.Colleague, output)).Status);
        Assert.Equal(Done, await scenario.ReviewAsync(scenario.Dean, output, "return", "Bổ sung đồng tác giả"));
        Assert.Equal(Done, await JoinAsync(scenario.Colleague, output));
        await scenario.ConfirmOnlyRequestAsync(output);
        Assert.Equal("REJECTED", await scenario.ReadStatusAsync(output));
    }

    [Fact]
    public async Task The_same_work_is_declared_once_a_year()
    {
        var scenario = await CreateAsync(database);
        var title = scenario.NewTitle();
        var doi = $"10.1000/{Guid.NewGuid():N}";
        Assert.Equal(HttpStatusCode.OK, (await DeclareAsync(scenario.Author, Declaration(title, doi: doi))).Status);

        var sameTitle = Declaration($"  {title.ToUpperInvariant().Replace(" ", "  ")} ", category: "BOOK");
        Assert.Equal(HttpStatusCode.Conflict, (await DeclareAsync(scenario.Colleague, sameTitle)).Status);
        var sameDoi = Declaration(scenario.NewTitle(), doi: $"https://doi.org/{doi.ToUpperInvariant()}");
        Assert.Equal(HttpStatusCode.Conflict, (await DeclareAsync(scenario.Colleague, sameDoi)).Status);

        var matches = await GetAsync(scenario.Colleague, $"{OutputsPath}/matches?academicYear=2026&title=khac&doiOrCode={Uri.EscapeDataString($"doi:{doi}")}");
        var match = Assert.Single(matches.EnumerateArray());
        Assert.Equal(title, match.GetProperty("content").GetProperty("title").GetString());
        Assert.True(match.GetProperty("hasLead").GetBoolean());
        Assert.False(match.GetProperty("isOwn").GetBoolean());
    }

    [Fact]
    public async Task Two_people_who_declare_the_same_work_at_once_make_one_output()
    {
        var scenario = await CreateAsync(database);
        var title = scenario.NewTitle();
        var answers = await Task.WhenAll(new[] { scenario.Author, scenario.Colleague, scenario.Head }
            .Select(browser => DeclareAsync(browser, Declaration(title))));
        Assert.Equal([HttpStatusCode.OK, HttpStatusCode.Conflict, HttpStatusCode.Conflict], answers.Select(answer => answer.Status).Order());
    }

    [Fact]
    public async Task Linked_authors_fit_in_the_declared_number()
    {
        var scenario = await CreateAsync(database);
        var output = await scenario.DeclareAsync(role: CoAuthor, totalAuthors: 3);
        Assert.Equal(Done, await JoinAsync(scenario.Colleague, output));
        await scenario.ConfirmOnlyRequestAsync(output);
        Assert.Equal(HttpStatusCode.Conflict, (await JoinAsync(scenario.Colleague, output)).Status);
        Assert.Equal(HttpStatusCode.Conflict, (await JoinAsync(scenario.Head, output)).Status);
        Assert.Equal(Done, await JoinAsync(scenario.Head, output, Lead));
        await scenario.ConfirmOnlyRequestAsync(output);
        Assert.Equal(HttpStatusCode.Conflict, (await JoinAsync(scenario.Dean, output, Lead)).Status);
        Assert.Equal(HttpStatusCode.Conflict, await scenario.EditAsync(output, Declaration(scenario.NewTitle(), CoAuthor, 2)));

        Assert.Equal(HttpStatusCode.Forbidden, (await LeaveAsync(scenario.Author, output)).Status);
        Assert.Equal(Done, await LeaveAsync(scenario.Head, output));
        Assert.Equal(HttpStatusCode.NotFound, await StatusAsync(scenario.OtherHead, $"{OutputsPath}/{Guid.NewGuid()}"));
    }

    [Fact]
    public async Task A_new_author_sends_a_verified_output_back_to_the_secretary()
    {
        var scenario = await CreateAsync(database);
        var output = await scenario.DeclareAsync();
        Assert.Equal(Done, await scenario.ReviewAsync(scenario.Secretary, output, "verify"));
        Assert.Equal(Done, await JoinAsync(scenario.Colleague, output));
        await scenario.ConfirmOnlyRequestAsync(output);
        Assert.Equal("PENDING", await scenario.ReadStatusAsync(output));
        Assert.Equal(HttpStatusCode.Conflict, (await scenario.ReviewAsync(scenario.Dean, output, "approve")).Status);
    }

    [Fact]
    public async Task An_author_who_leaves_sends_a_verified_output_back_to_the_secretary()
    {
        var scenario = await CreateAsync(database);
        var output = await scenario.DeclareAsync();
        Assert.Equal(Done, await JoinAsync(scenario.Colleague, output));
        await scenario.ConfirmOnlyRequestAsync(output);
        Assert.Equal(Done, await scenario.ReviewAsync(scenario.Secretary, output, "verify"));
        Assert.Equal(Done, await LeaveAsync(scenario.Colleague, output));
        Assert.Equal("PENDING", await scenario.ReadStatusAsync(output));
        Assert.Equal(HttpStatusCode.Conflict, (await scenario.ReviewAsync(scenario.Dean, output, "approve")).Status);
    }

    [Fact]
    public async Task A_title_typed_with_separate_accents_is_the_same_title()
    {
        var scenario = await CreateAsync(database);
        var title = $"{scenario.NewTitle()} Nghiên cứu tiếng Việt";
        Assert.Equal(HttpStatusCode.OK, (await DeclareAsync(scenario.Author, Declaration(title.Normalize(NormalizationForm.FormC)))).Status);
        Assert.Equal(HttpStatusCode.Conflict,
            (await DeclareAsync(scenario.Colleague, Declaration(title.Normalize(NormalizationForm.FormD)))).Status);
    }

    [Fact]
    public async Task An_old_page_does_not_overwrite_or_approve_newer_data()
    {
        var scenario = await CreateAsync(database);
        var output = await scenario.DeclareAsync();
        var old = await scenario.ReadVersionAsync(output);
        Assert.Equal(HttpStatusCode.NoContent, await scenario.EditAsync(output, Declaration(scenario.NewTitle())));
        Assert.Equal(HttpStatusCode.Conflict, await scenario.EditAsync(output, Declaration(scenario.NewTitle()), version: old));
        var verify = await LecturerScenario.WriteAsync(scenario.Secretary, HttpMethod.Post, $"{OutputsPath}/{output}/verify", new { version = old }, true);
        Assert.Equal(HttpStatusCode.Conflict, verify.Status);
    }

    [Theory]
    [InlineData("academicYear", "2050")]
    [InlineData("academicYear", "")]
    [InlineData("category", "NOVEL")]
    [InlineData("title", "  ")]
    [InlineData("role", "EDITOR")]
    [InlineData("totalAuthors", "0")]
    [InlineData("totalAuthors", "1,5")]
    public async Task Wrong_fields_are_refused(string field, string value)
    {
        var scenario = await CreateAsync(database);
        var fields = Declaration(scenario.NewTitle());
        fields[field] = value;
        Assert.Equal(HttpStatusCode.BadRequest, (await DeclareAsync(scenario.Author, fields)).Status);
    }

    [Fact]
    public async Task The_evidence_must_be_a_pdf()
    {
        var scenario = await CreateAsync(database);
        var fields = Declaration(scenario.NewTitle());
        Assert.Equal(HttpStatusCode.BadRequest, (await SendAsync(scenario.Author, HttpMethod.Post, OutputsPath, fields, null)).Status);
        Assert.Equal(HttpStatusCode.BadRequest, (await SendAsync(scenario.Author, HttpMethod.Post, OutputsPath, fields, "text"u8.ToArray())).Status);
        Assert.Equal(HttpStatusCode.BadRequest,
            (await DeclareAsync(scenario.Author, Declaration(scenario.NewTitle(), CoAuthor, totalAuthors: 1))).Status);
        Assert.Equal(HttpStatusCode.OK, (await DeclareAsync(scenario.Author, fields)).Status);
    }

    [Fact]
    public async Task The_list_filters_and_counts()
    {
        var scenario = await CreateAsync(database);
        var title = scenario.NewTitle();
        await scenario.DeclareAsync(title);
        await scenario.DeclareAsync(browser: scenario.Colleague, category: "BOOK");
        await scenario.ApproveNewAsync();

        async Task<int> CountAsync(string filters, HttpClient? browser = null) =>
            (await GetAsync(browser ?? scenario.Dean, $"{OutputsPath}?{filters}")).GetProperty("total").GetInt32();
        Assert.Equal(3, await CountAsync(""));
        Assert.Equal(2, await CountAsync("status=PENDING"));
        Assert.Equal(1, await CountAsync("status=APPROVED"));
        Assert.Equal(1, await CountAsync("category=BOOK"));
        Assert.Equal(2, await CountAsync($"departmentId={scenario.Department}"));
        Assert.Equal(0, await CountAsync("academicYear=2025"));
        Assert.Equal(1, await CountAsync($"search={Uri.EscapeDataString(title)}"));
        Assert.Equal(0, await CountAsync("mine=true"));
        Assert.Equal(2, await CountAsync("mine=true", scenario.Author));
        Assert.Equal(1, (await GetAsync(scenario.Dean, $"{OutputsPath}?status=PENDING")).GetProperty("counts").GetProperty("approved").GetInt32());
        Assert.Equal(HttpStatusCode.BadRequest, await StatusAsync(scenario.Dean, $"{OutputsPath}?status=OTHER"));
    }
}
