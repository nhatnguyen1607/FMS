using System.Net;

namespace Fms.Api.Tests;

public sealed class CurriculumTests(DatabaseFixture database)
{
    private const string ProgramsPath = "/api/v1/programs";

    [Fact]
    public async Task Programmes_are_read_inside_the_faculty()
    {
        var scenario = await SyllabusScenario.CreateAsync(database);
        var path = $"{ProgramsPath}/{scenario.Program}";
        foreach (var browser in new[] { database.Admin, scenario.Dean, scenario.ViceDean, scenario.Secretary, scenario.Head })
        {
            Assert.Equal(HttpStatusCode.OK, await ResearchScenario.StatusAsync(browser, path));
            Assert.Contains($"{scenario.Program}", (await ResearchScenario.GetAsync(browser, ProgramsPath)).GetRawText());
        }
        foreach (var browser in new[] { scenario.Lecturer, scenario.ResearchViceDean })
        {
            Assert.Equal(HttpStatusCode.Forbidden, await ResearchScenario.StatusAsync(browser, path));
            Assert.Equal(HttpStatusCode.Forbidden, await ResearchScenario.StatusAsync(browser, ProgramsPath));
        }
        var stranger = database.SignIn(database.UserFor("Dean"));
        Assert.Equal(HttpStatusCode.NotFound, await ResearchScenario.StatusAsync(stranger, path));
        Assert.DoesNotContain($"{scenario.Program}", (await ResearchScenario.GetAsync(stranger, ProgramsPath)).GetRawText());
    }

    [Fact]
    public async Task A_programme_applies_until_the_major_gets_a_new_one()
    {
        var scenario = await SyllabusScenario.CreateAsync(database);
        await scenario.AddProgramAsync(2027, scenario.Course);
        var program = (await ResearchScenario.GetAsync(scenario.Dean, $"{ProgramsPath}/{scenario.Program}")).GetProperty("program");
        Assert.Equal((2024, 2026, 1, 3), (program.GetProperty("firstCohort").GetInt32(), program.GetProperty("lastCohort").GetInt32(),
            program.GetProperty("courses").GetInt32(), program.GetProperty("outcomes").GetInt32()));
    }

    [Theory]
    [InlineData("POST")]
    [InlineData("PUT")]
    [InlineData("DELETE")]
    public async Task Nobody_changes_a_programme_in_FMS(string method)
    {
        var scenario = await SyllabusScenario.CreateAsync(database);
        foreach (var path in new[] { ProgramsPath, $"{ProgramsPath}/{scenario.Program}" })
        {
            using var request = DatabaseFixture.CreateWriteRequest(new(method), path, new { }, true);
            using var response = await database.Admin.SendAsync(request, TestContext.Current.CancellationToken);
            Assert.Contains(response.StatusCode, new[] { HttpStatusCode.MethodNotAllowed, HttpStatusCode.NotFound });
        }
    }
}
