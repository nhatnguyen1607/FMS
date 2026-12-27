using System.Net;
using static Fms.Api.Tests.ThesisScenario;

namespace Fms.Api.Tests;

public sealed class ThesisPermissionTests(DatabaseFixture database)
{
    [Fact]
    public async Task Everyone_sees_only_the_theses_of_their_scope()
    {
        var scenario = await CreateAsync(database);
        var thesis = await scenario.RegisterAsync();
        var (_, stranger) = await scenario.AddPersonAsync("Lecturer");
        var (_, training) = await scenario.AddPersonAsync("ViceDean", portfolio: "training");
        var (_, research) = await scenario.AddPersonAsync("ViceDean", portfolio: "research");

        foreach (var browser in new[] { scenario.Secretary, scenario.Dean, scenario.Head, scenario.Supervisor, training })
        {
            Assert.Equal(HttpStatusCode.OK, await StatusAsync(browser, $"{ThesesPath}/{thesis}"));
            var list = await GetAsync(browser, $"{ThesesPath}?facultyId={scenario.Faculty}");
            Assert.Equal(1, list.GetProperty("total").GetInt32());
        }
        foreach (var browser in new[] { scenario.OtherHead, stranger, scenario.Reviewer, database.Dean })
        {
            Assert.Equal(HttpStatusCode.NotFound, await StatusAsync(browser, $"{ThesesPath}/{thesis}"));
            Assert.Equal(HttpStatusCode.NotFound, await StatusAsync(browser, $"{ThesesPath}/{thesis}/draft"));
            Assert.Equal(0, (await GetAsync(browser, $"{ThesesPath}?facultyId={scenario.Faculty}")).GetProperty("total").GetInt32());
        }
        foreach (var browser in new[] { research, database.Admin })
            foreach (var path in new[] { ThesesPath, CouncilsPath, $"{ThesesPath}/{thesis}", $"{ThesesPath}/{thesis}/draft" })
                Assert.Equal(HttpStatusCode.Forbidden, await StatusAsync(browser, path));
        Assert.Equal(HttpStatusCode.Unauthorized, await StatusAsync(database.CreateBrowser(), ThesesPath));

        Assert.Equal(Done, await scenario.ChooseReviewerAsync(thesis, scenario.ReviewerId));
        Assert.Equal(HttpStatusCode.OK, await StatusAsync(scenario.Reviewer, $"{ThesesPath}/{thesis}"));
    }

    [Fact]
    public async Task Only_the_secretary_and_the_own_head_register()
    {
        var scenario = await CreateAsync(database);
        foreach (var browser in new[] { scenario.Dean, scenario.Supervisor, database.Admin })
            Assert.Equal(HttpStatusCode.Forbidden, await RegisterAsync(scenario, browser));
        Assert.Equal(HttpStatusCode.BadRequest, await RegisterAsync(scenario, scenario.OtherHead));
        Assert.Equal(HttpStatusCode.BadRequest, await RegisterAsync(scenario, database.BrowserFor("Secretary")));
        Assert.Equal(HttpStatusCode.OK, await RegisterAsync(scenario, scenario.Head));
        Assert.Equal(HttpStatusCode.OK, await RegisterAsync(scenario, scenario.Secretary));
    }

    [Fact]
    public async Task Each_milestone_belongs_to_one_role()
    {
        var scenario = await CreateAsync(database);
        var thesis = await scenario.RegisterAsync();
        foreach (var browser in new[] { scenario.Secretary, scenario.Dean, scenario.Head })
        {
            Assert.Equal(HttpStatusCode.Forbidden, (await scenario.ApproveOutlineAsync(thesis, browser)).Status);
            Assert.Equal(HttpStatusCode.Forbidden, (await scenario.UploadAsync(thesis, browser)).Status);
        }
        Assert.Equal(Done, await scenario.ApproveOutlineAsync(thesis));
        Assert.Equal(Done, await scenario.UploadAsync(thesis));
        foreach (var browser in new[] { scenario.Supervisor, scenario.Dean, scenario.Head })
        {
            Assert.Equal(HttpStatusCode.Forbidden, (await scenario.SaveRateAsync(thesis, 5, browser)).Status);
            Assert.Equal(HttpStatusCode.Forbidden,
                (await WriteAsync(browser, HttpMethod.Post, $"{ThesesPath}/{thesis}/fail", new { reason = "Nghỉ học" })).Status);
            Assert.Equal(HttpStatusCode.Forbidden, (await WriteAsync(browser, HttpMethod.Put, $"{ThesesPath}/deadlines",
                new { semesterId = scenario.Semester, dates = Dates })).Status);
        }
        foreach (var browser in new[] { scenario.Secretary, scenario.Supervisor, scenario.Dean })
            Assert.Equal(HttpStatusCode.Forbidden, (await scenario.ChooseReviewerAsync(thesis, scenario.ReviewerId, browser)).Status);
    }

    [Fact]
    public async Task A_dean_who_supervises_does_the_part_of_the_supervisor()
    {
        var scenario = await CreateAsync(database);
        var (deanId, dean) = await scenario.AddPersonAsync("Dean");
        var result = await WriteAsync(scenario.Secretary, HttpMethod.Post, ThesesPath,
            scenario.Registration(await scenario.AddStudentAsync(), supervisor: deanId));
        Assert.Equal(HttpStatusCode.OK, result.Status);
        var list = await GetAsync(dean, ThesesPath);
        var thesis = list.GetProperty("items")[0].GetProperty("id").GetGuid();
        Assert.Equal(HttpStatusCode.Forbidden, (await scenario.ApproveOutlineAsync(thesis, scenario.Dean)).Status);
        Assert.Equal(Done, await scenario.ApproveOutlineAsync(thesis, dean));
    }

    [Fact]
    public async Task Councils_are_made_by_the_head_and_reviewed_by_the_dean()
    {
        var scenario = await CreateAsync(database);
        var council = await scenario.CreateCouncilAsync(await scenario.PrepareAsync());
        foreach (var browser in new[] { scenario.Secretary, scenario.Dean, scenario.Supervisor })
        {
            Assert.Equal(HttpStatusCode.Forbidden, (await WriteAsync(browser, HttpMethod.Post, CouncilsPath, scenario.Council([]))).Status);
            Assert.Equal(HttpStatusCode.Forbidden, (await scenario.MoveAsync(browser, council, "submit")).Status);
        }
        Assert.Equal(HttpStatusCode.NotFound, (await scenario.MoveAsync(scenario.OtherHead, council, "submit")).Status);
        Assert.Equal(HttpStatusCode.NotFound, await StatusAsync(scenario.OtherHead, $"{CouncilsPath}/{council}"));
        Assert.Equal(HttpStatusCode.OK, await StatusAsync(scenario.SecretaryOfCouncil, $"{CouncilsPath}/{council}"));

        Assert.Equal(Done, await scenario.MoveAsync(scenario.Head, council, "submit"));
        var (_, training) = await scenario.AddPersonAsync("ViceDean", portfolio: "training");
        foreach (var browser in new[] { scenario.Head, scenario.Secretary, training, database.Admin })
            Assert.Equal(HttpStatusCode.Forbidden, (await scenario.MoveAsync(browser, council, "approve")).Status);
        Assert.Equal(HttpStatusCode.NotFound, (await scenario.MoveAsync(database.Dean, council, "approve")).Status);
        Assert.Equal(Done, await scenario.MoveAsync(scenario.Dean, council, "approve"));
    }

    [Fact]
    public async Task Changes_need_the_app_header()
    {
        var scenario = await CreateAsync(database);
        var thesis = await scenario.RegisterAsync();
        Assert.Equal(HttpStatusCode.BadRequest,
            (await WriteAsync(scenario.Supervisor, HttpMethod.Post, $"{ThesesPath}/{thesis}/outline-approval", includeHeader: false)).Status);
        Assert.Equal(1, CurrentStep(await scenario.ReadAsync(thesis)));
        Assert.Equal(Done, await scenario.ApproveOutlineAsync(thesis));
        Assert.Equal(HttpStatusCode.BadRequest, (await scenario.UploadAsync(thesis, includeHeader: false)).Status);
        Assert.Equal(2, CurrentStep(await scenario.ReadAsync(thesis)));
    }

    private static async Task<HttpStatusCode> RegisterAsync(ThesisScenario scenario, HttpClient browser) =>
        (await WriteAsync(browser, HttpMethod.Post, ThesesPath, scenario.Registration(await scenario.AddStudentAsync()))).Status;

    private static Task<HttpStatusCode> StatusAsync(HttpClient browser, string path) => LecturerScenario.GetStatusAsync(browser, path);
}
