using System.Net;
using System.Text.Json;
using static Fms.Api.Tests.TeachingScenario;

namespace Fms.Api.Tests;

public sealed class CatalogTests(DatabaseFixture database)
{
    private const string CoursesPath = "/api/v1/courses";

    private static object Course(Guid? department, string code, string name = "Cơ sở dữ liệu", int credits = 3, Guid? major = null) =>
        new { departmentId = department, majorId = major, code, name, credits };

    [Fact]
    public async Task Semesters_come_from_the_plan_of_the_school_and_cannot_be_written()
    {
        var school = await TeachingScenario.CreateAsync(database);

        var semesters = (await GetAsync(school.Head, "/api/v1/semesters")).EnumerateArray()
            .Select(item => $"{item.GetProperty("code")} {item.GetProperty("startsOn")} {item.GetProperty("endsOn")}").ToArray();

        Assert.Contains("20261 2026-08-17 2027-01-17", semesters);
        Assert.Contains("20262 2027-01-04 2027-06-20", semesters);
        Assert.Equal(HttpStatusCode.MethodNotAllowed,
            await DatabaseFixture.WriteAsync(database.Admin, HttpMethod.Post, "/api/v1/semesters", new { code = "20263" }));
    }

    [Fact]
    public async Task Secretary_adds_changes_and_deletes_a_course_and_history_keeps_it()
    {
        var school = await TeachingScenario.CreateAsync(database);
        var code = $"C{Guid.NewGuid():N}"[..12];

        Assert.Equal((HttpStatusCode.OK, null), await WriteAsync(school.Secretary, HttpMethod.Post, CoursesPath, Course(school.Department, code)));
        var course = (await GetAsync(school.Secretary, $"{CoursesPath}?search={code}")).GetProperty("items")[0];
        var id = course.GetProperty("id").GetGuid();
        Assert.Equal((HttpStatusCode.NoContent, null),
            await WriteAsync(school.Secretary, HttpMethod.Put, $"{CoursesPath}/{id}", Course(null, code, credits: 4)));
        Assert.Equal(4, (await GetAsync(school.Head, $"{CoursesPath}?search={code}")).GetProperty("items")[0].GetProperty("credits").GetInt32());
        Assert.Equal((HttpStatusCode.NoContent, null), await WriteAsync(school.Secretary, HttpMethod.Delete, $"{CoursesPath}/{id}"));

        Assert.Equal(["course.created", "course.updated", "course.deleted"], (await database.ReadHistoryAsync(id)).Select(row => row.Action));
    }

    [Fact]
    public async Task Course_with_a_used_code_a_foreign_place_or_a_section_is_refused()
    {
        var school = await TeachingScenario.CreateAsync(database);
        var code = $"C{Guid.NewGuid():N}"[..12];
        await WriteAsync(school.Secretary, HttpMethod.Post, CoursesPath, Course(school.Department, code));

        Assert.Equal(HttpStatusCode.Conflict,
            (await WriteAsync(school.Secretary, HttpMethod.Post, CoursesPath, Course(school.OtherDepartment, code))).Status);
        Assert.Equal(HttpStatusCode.BadRequest,
            (await WriteAsync(school.Secretary, HttpMethod.Post, CoursesPath, Course(database.OwnDepartment, code + "X"))).Status);
        Assert.Equal(HttpStatusCode.NotFound,
            (await WriteAsync(database.BrowserFor("Secretary"), HttpMethod.Put, $"{CoursesPath}/{school.Course}", Course(null, code + "Y"))).Status);
        await school.AddSectionAsync(school.Section());
        Assert.Equal(HttpStatusCode.Conflict, (await WriteAsync(school.Secretary, HttpMethod.Delete, $"{CoursesPath}/{school.Course}")).Status);
    }

    [Fact]
    public async Task Only_the_secretary_changes_courses_and_the_list_stays_in_scope()
    {
        var school = await TeachingScenario.CreateAsync(database);
        foreach (var browser in new[] { school.Dean, school.Head, database.Admin })
            Assert.Equal(HttpStatusCode.Forbidden,
                (await WriteAsync(browser, HttpMethod.Post, CoursesPath, Course(school.Department, "DENIED"))).Status);
        Assert.Equal(HttpStatusCode.Forbidden, await LecturerScenario.GetStatusAsync(database.BrowserFor("Lecturer"), CoursesPath));
        Assert.Equal(HttpStatusCode.BadRequest, (await WriteAsync(school.Secretary, HttpMethod.Post, CoursesPath,
            Course(school.Department, "NOHEADER"), includeHeader: false)).Status);

        Assert.Equal([school.Course], ReadIds(await GetAsync(school.Head, CoursesPath)));
        Assert.Equal(new[] { school.Course, school.OtherCourse }.Order(), ReadIds(await GetAsync(school.Dean, CoursesPath)).Order());
    }

    private static Guid[] ReadIds(JsonElement page) =>
        [.. page.GetProperty("items").EnumerateArray().Select(item => item.GetProperty("id").GetGuid())];
}
