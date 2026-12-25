using System.Net;
using static Fms.Api.Tests.TeachingScenario;

namespace Fms.Api.Tests;

public sealed class TeachingPermissionTests(DatabaseFixture database)
{
    [Fact]
    public async Task Each_role_sees_the_plans_of_its_scope()
    {
        var school = await TeachingScenario.CreateAsync(database);
        var trainingDean = database.SignIn(await school.AddPersonAsync("ViceDean", portfolio: "training"));
        var researchDean = database.SignIn(await school.AddPersonAsync("ViceDean", portfolio: "research"));
        var lecturer = database.SignIn(await school.AddLecturerAsync());

        foreach (var browser in new[] { school.Dean, trainingDean, school.Secretary })
            Assert.Equal(2, (await GetAsync(browser, PlansPath)).GetProperty("total").GetInt32());
        Assert.Equal(1, (await GetAsync(school.Head, PlansPath)).GetProperty("total").GetInt32());
        Assert.Equal(2, (await GetAsync(database.Admin, $"{PlansPath}?facultyId={school.Faculty}")).GetProperty("total").GetInt32());
        foreach (var browser in new[] { researchDean, lecturer })
        {
            Assert.Equal(HttpStatusCode.Forbidden, await LecturerScenario.GetStatusAsync(browser, PlansPath));
            Assert.Equal(HttpStatusCode.Forbidden, await LecturerScenario.GetStatusAsync(browser, $"{PlansPath}/{school.Plan}"));
        }
        foreach (var browser in new[] { school.OtherHead, database.Dean })
            Assert.Equal(HttpStatusCode.NotFound, await LecturerScenario.GetStatusAsync(browser, $"{PlansPath}/{school.Plan}"));
    }

    [Fact]
    public async Task Only_the_secretary_opens_a_term_and_enters_sections()
    {
        var school = await TeachingScenario.CreateAsync(database);
        var section = await school.AddSectionAsync(school.Section());
        var trainingDean = database.SignIn(await school.AddPersonAsync("ViceDean", portfolio: "training"));

        foreach (var browser in new[] { school.Dean, trainingDean, school.Head, database.Admin, database.BrowserFor("Lecturer") })
        {
            Assert.Equal(HttpStatusCode.Forbidden,
                (await WriteAsync(browser, HttpMethod.Post, $"{PlansPath}/open", new { semesterId = school.Semester })).Status);
            Assert.Equal(HttpStatusCode.Forbidden,
                (await WriteAsync(browser, HttpMethod.Post, $"{PlansPath}/{school.Plan}/sections", school.Section())).Status);
            Assert.Equal(HttpStatusCode.Forbidden,
                (await WriteAsync(browser, HttpMethod.Put, $"{SectionsPath}/{section}", school.Section())).Status);
            Assert.Equal(HttpStatusCode.Forbidden, (await WriteAsync(browser, HttpMethod.Delete, $"{SectionsPath}/{section}")).Status);
        }
        var stranger = database.BrowserFor("Secretary");
        Assert.Equal(HttpStatusCode.NotFound,
            (await WriteAsync(stranger, HttpMethod.Post, $"{PlansPath}/{school.Plan}/sections", school.Section())).Status);
        Assert.Equal(HttpStatusCode.NotFound, (await WriteAsync(stranger, HttpMethod.Delete, $"{SectionsPath}/{section}")).Status);
    }

    [Fact]
    public async Task Only_the_head_of_the_department_assigns_and_submits()
    {
        var school = await TeachingScenario.CreateAsync(database);
        var section = await school.AddSectionAsync(school.Section());
        var lecturer = await school.AddLecturerAsync();

        foreach (var browser in new[] { school.Dean, school.Secretary, database.Admin })
        {
            Assert.Equal(HttpStatusCode.Forbidden, (await AssignAsync(browser, section, lecturer)).Status);
            Assert.Equal(HttpStatusCode.Forbidden, (await school.MoveAsync(browser, "submit")).Status);
            Assert.Equal(HttpStatusCode.Forbidden,
                await LecturerScenario.GetStatusAsync(browser, $"{SectionsPath}/{section}/candidates"));
        }
        Assert.Equal(HttpStatusCode.NotFound, (await AssignAsync(school.OtherHead, section, lecturer)).Status);
        Assert.Equal(HttpStatusCode.NotFound, (await school.MoveAsync(school.OtherHead, "submit")).Status);
        Assert.Equal(HttpStatusCode.NoContent, (await AssignAsync(school.Head, section, lecturer)).Status);
    }

    [Fact]
    public async Task Only_the_dean_of_the_faculty_reviews()
    {
        var school = await TeachingScenario.CreateAsync(database);
        await school.SubmitOneSectionAsync();
        var trainingDean = database.SignIn(await school.AddPersonAsync("ViceDean", portfolio: "training"));

        foreach (var step in new[] { "approve", "reject", "reopen" })
        {
            foreach (var browser in new[] { school.Head, trainingDean, school.Secretary, database.Admin })
                Assert.Equal(HttpStatusCode.Forbidden, (await school.MoveAsync(browser, step, "Lý do")).Status);
            Assert.Equal(HttpStatusCode.NotFound, (await school.MoveAsync(database.Dean, step, "Lý do")).Status);
        }
        Assert.Equal(HttpStatusCode.NoContent, (await school.MoveAsync(school.Dean, "approve")).Status);
    }

    [Fact]
    public async Task Changes_need_the_app_header_and_a_signed_in_person()
    {
        var school = await TeachingScenario.CreateAsync(database);
        var paths = new[] { $"{PlansPath}/open", $"{PlansPath}/{school.Plan}/sections", $"{PlansPath}/{school.Plan}/submit" };
        using var stranger = database.CreateBrowser();

        foreach (var path in paths)
        {
            Assert.Equal(HttpStatusCode.BadRequest, (await WriteAsync(school.Secretary, HttpMethod.Post, path, new { }, includeHeader: false)).Status);
            Assert.Equal(HttpStatusCode.Unauthorized, await DatabaseFixture.WriteAsync(stranger, HttpMethod.Post, path, new { }));
        }
        Assert.Equal(HttpStatusCode.Unauthorized, await LecturerScenario.GetStatusAsync(stranger, PlansPath));
        Assert.Equal(HttpStatusCode.Unauthorized, await LecturerScenario.GetStatusAsync(stranger, $"/api/v1/my-teaching?semesterId={school.Semester}"));
    }

    [Fact]
    public async Task Missing_hours_are_shown_to_the_lecturer_the_own_head_and_the_dean_only()
    {
        var school = await TeachingScenario.CreateAsync(database);
        await school.ConfigureHoursAsync();
        var own = await school.AddLecturerAsync();
        var guest = await school.AddLecturerAsync(school.OtherDepartment);
        foreach (var lecturer in new[] { own, guest }) await school.SetQuotaAsync(lecturer, 100);
        var section = await school.AddSectionAsync(school.Section());
        await AssignAsync(school.Head, section, guest);

        async Task<(bool, decimal?)> ReadHoursAsync(HttpClient browser)
        {
            var lecturer = (await school.ReadSectionAsync(browser, section)).GetProperty("lecturer");
            var missing = lecturer.GetProperty("missingHours");
            return (lecturer.GetProperty("hoursVisible").GetBoolean(), missing.ValueKind == System.Text.Json.JsonValueKind.Null ? null : missing.GetDecimal());
        }
        Assert.Equal((true, 55), await ReadHoursAsync(school.Dean));
        Assert.Equal((false, null), await ReadHoursAsync(school.Head));
        Assert.Equal((false, null), await ReadHoursAsync(school.Secretary));
        Assert.Equal((false, null), await ReadHoursAsync(database.Admin));

        await AssignAsync(school.Head, section, own);
        Assert.Equal((true, 55), await ReadHoursAsync(school.Head));
        var mine = await GetAsync(database.SignIn(own), $"/api/v1/my-teaching?semesterId={school.Semester}");
        Assert.Equal(55, mine.GetProperty("missingHours").GetDecimal());
    }

    [Fact]
    public async Task Lecturer_sees_only_own_sections()
    {
        var school = await TeachingScenario.CreateAsync(database);
        var (first, second) = (await school.AddLecturerAsync(), await school.AddLecturerAsync());
        var section = await school.AddSectionAsync(school.Section());
        await AssignAsync(school.Head, section, first);
        await AssignAsync(school.Head, await school.AddSectionAsync(school.Section()), second);

        var path = $"/api/v1/my-teaching?semesterId={school.Semester}";
        var mine = await GetAsync(database.SignIn(first), path);
        Assert.Equal([section], mine.GetProperty("sections").EnumerateArray().Select(item => item.GetProperty("id").GetGuid()));
        Assert.Equal(HttpStatusCode.Forbidden, await LecturerScenario.GetStatusAsync(school.Secretary, path));
        var researchDean = database.SignIn(await school.AddPersonAsync("ViceDean", portfolio: "research"));
        Assert.Equal(HttpStatusCode.Forbidden, await LecturerScenario.GetStatusAsync(researchDean, path));
    }
}
