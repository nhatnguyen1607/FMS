using System.Net;
using System.Text.Json;
using static Fms.Api.Tests.TeachingScenario;

namespace Fms.Api.Tests;

public sealed class CatalogTests(DatabaseFixture database)
{
    private const string CoursesPath = "/api/v1/courses";

    [Fact]
    public async Task Semesters_are_listed_with_their_dates()
    {
        var school = await TeachingScenario.CreateAsync(database);

        var semesters = (await GetAsync(school.Head, "/api/v1/semesters")).EnumerateArray()
            .Select(item => $"{item.GetProperty("code")} {item.GetProperty("startsOn")} {item.GetProperty("endsOn")}").ToArray();

        Assert.Contains("20261 2026-08-17 2027-01-17", semesters);
        Assert.Contains("20262 2027-01-04 2027-06-20", semesters);
    }

    [Fact]
    public async Task Course_list_stays_in_scope()
    {
        var school = await TeachingScenario.CreateAsync(database);
        Assert.Equal(HttpStatusCode.Forbidden, await LecturerScenario.GetStatusAsync(database.BrowserFor("Lecturer"), CoursesPath));

        Assert.Equal([school.Course], ReadIds(await GetAsync(school.Head, CoursesPath)));
        Assert.Equal(new[] { school.Course, school.OtherCourse }.Order(), ReadIds(await GetAsync(school.Dean, CoursesPath)).Order());
    }

    private static Guid[] ReadIds(JsonElement page) =>
        [.. page.GetProperty("items").EnumerateArray().Select(item => item.GetProperty("id").GetGuid())];
}
