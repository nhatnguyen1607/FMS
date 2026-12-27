using System.Net;
using static Fms.Api.Tests.ResearchScenario;

namespace Fms.Api.Tests;

public sealed class ResearchPermissionTests(DatabaseFixture database)
{
    [Fact]
    public async Task Waiting_matches_detail_actions_for_every_role_and_status()
    {
        var s = await CreateAsync(database);
        var (_, guest) = await s.AddPersonAsync("Lecturer", faculty: database.OtherFaculty);
        var (_, dean) = await s.AddPersonAsync("Dean", faculty: database.OtherFaculty);
        var (_, secretary) = await s.AddPersonAsync("Secretary", faculty: database.OtherFaculty);
        var search = Guid.NewGuid().ToString("N");
        var path = $"{OutputsPath}?search={search}";
        var first = await s.DeclareAsync(search + " A", category: "ISI_Q12");
        Assert.Equal(Done, await JoinAsync(guest, first));
        await s.ConfirmOnlyRequestAsync(first);
        var second = await s.DeclareAsync(search + " B", category: "ISI_Q34");
        var own = await s.DeclareAsync(search + " C", browser: s.Dean);
        await s.DeclareAsync(search + " D", category: "BOOK");
        Assert.Equal(HttpStatusCode.BadRequest, await StatusAsync(s.Dean, path + "&waiting=maybe"));
        var indexed = await GetAsync(s.Dean, path + "&category=INDEXED");
        Assert.Equal(3, indexed.GetProperty("total").GetInt32());
        Assert.Equal([own, second, first], indexed.GetProperty("items").EnumerateArray().Select(row => row.GetProperty("id").GetGuid()));
        var pending = await GetAsync(s.Secretary, path + "&category=INDEXED&waiting=true");
        Assert.Equal([first, second, own], pending.GetProperty("items").EnumerateArray().Select(row => row.GetProperty("id").GetGuid()));
        Assert.Equal(Done, await s.ReviewAsync(s.Secretary, second, "return", "Bổ sung"));
        Assert.Equal(Done, await s.ReviewAsync(s.Secretary, own, "verify"));
        await CheckAsync();
        Assert.Equal(Done, await s.ReviewAsync(s.Secretary, first, "verify"));
        await CheckAsync();
        Assert.Equal(Done, await s.ReviewAsync(s.Dean, first, "approve"));
        await CheckAsync();

        async Task CheckAsync()
        {
            foreach (var browser in new[] { s.Author, s.Colleague, s.Dean, s.Secretary, s.ResearchViceDean, s.TrainingViceDean,
                s.Head, s.OtherHead, dean, secretary, guest })
            {
                var expected = new List<(Guid Id, DateTimeOffset Since)>();
                var all = await GetAsync(browser, path);
                foreach (var item in all.GetProperty("items").EnumerateArray())
                {
                    var id = item.GetProperty("id").GetGuid();
                    var can = (await s.ReadAsync(id, browser)).GetProperty("can");
                    var since = item.GetProperty("waitingSince");
                    Assert.Equal(item.GetProperty("status").GetString() is "PENDING" or "VERIFIED",
                        since.ValueKind == System.Text.Json.JsonValueKind.String);
                    var decides = can.GetProperty("verify").GetBoolean() || can.GetProperty("approve").GetBoolean();
                    Assert.Equal(decides, item.GetProperty("mayDecide").GetBoolean());
                    if (decides)
                        expected.Add((id, since.GetDateTimeOffset()));
                }
                var waiting = await GetAsync(browser, path + "&waiting=true");
                Assert.Equal(expected.Count, waiting.GetProperty("total").GetInt32());
                Assert.Equal(expected.OrderBy(row => row.Since).Select(row => row.Id),
                    waiting.GetProperty("items").EnumerateArray().Select(row => row.GetProperty("id").GetGuid()));
            }
        }
    }

    [Fact]
    public async Task Everyone_sees_only_the_outputs_of_their_scope()
    {
        var scenario = await CreateAsync(database);
        var output = await scenario.DeclareAsync();

        foreach (var browser in new[] { scenario.Author, scenario.Head, scenario.Secretary, scenario.Dean, scenario.ResearchViceDean })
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
        foreach (var path in new[] { OutputsPath, $"{OutputsPath}/{output}", $"{OutputsPath}/{output}/evidence" })
            Assert.Equal(HttpStatusCode.Forbidden, await StatusAsync(database.Admin, path));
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
        await scenario.ConfirmOnlyRequestAsync(output, scenario.Dean);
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
        await scenario.ConfirmOnlyRequestAsync(output);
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
        await scenario.ConfirmOnlyRequestAsync(output);
        Assert.Equal(HttpStatusCode.Forbidden, await scenario.EditAsync(output, Declaration(scenario.NewTitle()), scenario.Colleague));
        Assert.Equal(HttpStatusCode.Forbidden, await scenario.EditAsync(output, Declaration(scenario.NewTitle()), scenario.Dean));
        Assert.Equal(HttpStatusCode.Forbidden, await scenario.EditAsync(output, Declaration(scenario.NewTitle()), scenario.Secretary));
        Assert.Equal(HttpStatusCode.NoContent, await scenario.EditAsync(output, Declaration(scenario.NewTitle())));
    }
}
