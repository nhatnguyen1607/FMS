using System.Net;
using static Fms.Api.Tests.ResearchScenario;

namespace Fms.Api.Tests;

public sealed class ResearchPermissionTests(DatabaseFixture database)
{
    [Fact]
    public async Task Everyone_sees_only_the_outputs_of_their_scope()
    {
        var scenario = await CreateAsync(database);
        var output = await scenario.DeclareAsync();

        foreach (var browser in new[] { scenario.Author, scenario.Head, scenario.Secretary, scenario.Dean, scenario.ResearchViceDean, database.Admin })
        {
            Assert.Equal(HttpStatusCode.OK, await StatusAsync(browser, $"{OutputsPath}/{output}"));
            Assert.Equal(HttpStatusCode.OK, await StatusAsync(browser, $"{OutputsPath}/{output}/evidence"));
            Assert.Equal(1, (await GetAsync(browser, $"{OutputsPath}?facultyId={scenario.Faculty}")).GetProperty("total").GetInt32());
        }
        foreach (var browser in new[] { scenario.Colleague, scenario.OtherHead, scenario.TrainingViceDean, database.Dean, database.BrowserFor("Secretary") })
        {
            Assert.Equal(HttpStatusCode.NotFound, await StatusAsync(browser, $"{OutputsPath}/{output}"));
            Assert.Equal(HttpStatusCode.NotFound, await StatusAsync(browser, $"{OutputsPath}/{output}/evidence"));
            Assert.Equal(0, (await GetAsync(browser, $"{OutputsPath}?facultyId={scenario.Faculty}")).GetProperty("total").GetInt32());
        }
        Assert.Equal(HttpStatusCode.Unauthorized, await StatusAsync(database.CreateBrowser(), OutputsPath));
        Assert.Equal(HttpStatusCode.Unauthorized, await StatusAsync(database.CreateBrowser(), $"{OutputsPath}/{output}/evidence"));
    }

    [Fact]
    public async Task Only_academic_roles_declare()
    {
        var scenario = await CreateAsync(database);
        foreach (var browser in new[] { scenario.Author, scenario.Head, scenario.Dean, scenario.ResearchViceDean, scenario.TrainingViceDean })
            Assert.Equal(HttpStatusCode.OK, (await DeclareAsync(browser, Declaration(scenario.NewTitle()))).Status);
        foreach (var browser in new[] { scenario.Secretary, database.Admin })
        {
            Assert.Equal(HttpStatusCode.Forbidden, (await DeclareAsync(browser, Declaration(scenario.NewTitle()))).Status);
            Assert.Equal(HttpStatusCode.Forbidden, await StatusAsync(browser, $"{OutputsPath}/matches?academicYear=2026&title=x"));
        }
        var withoutHeader = await SendAsync(scenario.Author, HttpMethod.Post, OutputsPath, Declaration(scenario.NewTitle()), ThesisScenario.Pdf(), false);
        Assert.Equal(HttpStatusCode.BadRequest, withoutHeader.Status);
    }

    [Fact]
    public async Task Only_the_secretary_verifies_and_only_the_dean_or_research_vice_dean_approves()
    {
        var scenario = await CreateAsync(database);
        var output = await scenario.DeclareAsync();
        foreach (var browser in new[] { scenario.Author, scenario.Head, scenario.Dean, scenario.ResearchViceDean, database.Admin })
            Assert.Equal(HttpStatusCode.Forbidden, (await scenario.ReviewAsync(browser, output, "verify")).Status);
        Assert.Equal(HttpStatusCode.NotFound, (await scenario.ReviewAsync(database.BrowserFor("Secretary"), output, "verify")).Status);
        Assert.Equal(HttpStatusCode.Conflict, (await scenario.ReviewAsync(scenario.Dean, output, "approve")).Status);

        Assert.Equal(Done, await scenario.ReviewAsync(scenario.Secretary, output, "verify"));
        foreach (var browser in new[] { scenario.Author, scenario.Head, scenario.Secretary, scenario.TrainingViceDean, database.Admin })
            Assert.Equal(HttpStatusCode.Forbidden, (await scenario.ReviewAsync(browser, output, "approve")).Status);
        Assert.Equal(HttpStatusCode.NotFound, (await scenario.ReviewAsync(database.Dean, output, "approve")).Status);
        Assert.Equal(Done, await scenario.ReviewAsync(scenario.ResearchViceDean, output, "approve"));
        Assert.Equal("APPROVED", await scenario.ReadStatusAsync(output));
    }

    [Fact]
    public async Task Nobody_reviews_an_output_they_wrote()
    {
        var scenario = await CreateAsync(database);
        var output = await scenario.DeclareAsync(browser: scenario.Dean);
        Assert.Equal(Done, await JoinAsync(scenario.ResearchViceDean, output));
        Assert.Equal(Done, await scenario.ReviewAsync(scenario.Secretary, output, "verify"));
        foreach (var browser in new[] { scenario.Dean, scenario.ResearchViceDean })
        {
            Assert.Equal(HttpStatusCode.Forbidden, (await scenario.ReviewAsync(browser, output, "approve")).Status);
            Assert.Equal(HttpStatusCode.Forbidden, (await scenario.ReviewAsync(browser, output, "return", "Lý do")).Status);
            Assert.False((await scenario.ReadAsync(output, browser)).GetProperty("can").GetProperty("approve").GetBoolean());
        }
        var (_, otherDean) = await scenario.AddPersonAsync("Dean");
        Assert.Equal(Done, await scenario.ReviewAsync(otherDean, output, "approve"));
    }

    [Fact]
    public async Task Another_faculty_sees_the_output_of_its_co_author_but_does_not_review_it()
    {
        var scenario = await CreateAsync(database);
        var output = await scenario.DeclareAsync();
        var (_, guest) = await scenario.AddPersonAsync("Lecturer", faculty: database.OtherFaculty);
        var (_, theirDean) = await scenario.AddPersonAsync("Dean", faculty: database.OtherFaculty);
        var (_, theirSecretary) = await scenario.AddPersonAsync("Secretary", faculty: database.OtherFaculty);
        Assert.Equal(HttpStatusCode.NotFound, await StatusAsync(theirDean, $"{OutputsPath}/{output}"));

        Assert.Equal(Done, await JoinAsync(guest, output));
        Assert.Equal(HttpStatusCode.OK, await StatusAsync(theirDean, $"{OutputsPath}/{output}"));
        Assert.Equal(HttpStatusCode.Forbidden, (await scenario.ReviewAsync(theirSecretary, output, "verify")).Status);
        Assert.Equal(Done, await scenario.ReviewAsync(scenario.Secretary, output, "verify"));
        Assert.Equal(HttpStatusCode.Forbidden, (await scenario.ReviewAsync(theirDean, output, "approve")).Status);
    }

    [Fact]
    public async Task Only_the_person_who_declared_edits()
    {
        var scenario = await CreateAsync(database);
        var output = await scenario.DeclareAsync();
        Assert.Equal(Done, await JoinAsync(scenario.Colleague, output));
        Assert.Equal(HttpStatusCode.Forbidden, await scenario.EditAsync(output, Declaration(scenario.NewTitle()), scenario.Colleague));
        Assert.Equal(HttpStatusCode.Forbidden, await scenario.EditAsync(output, Declaration(scenario.NewTitle()), scenario.Dean));
        Assert.Equal(HttpStatusCode.Forbidden, await scenario.EditAsync(output, Declaration(scenario.NewTitle()), scenario.Secretary));
        Assert.Equal(HttpStatusCode.NoContent, await scenario.EditAsync(output, Declaration(scenario.NewTitle())));
    }
}
