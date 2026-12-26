using System.Net;
using System.Text.Json;
using static Fms.Api.Tests.AdvisingScenario;

namespace Fms.Api.Tests;

public sealed class StudentResultTests(DatabaseFixture database)
{
    [Fact]
    public async Task Only_result_roles_see_student_data_and_the_list_counts_and_pages_filtered_rows()
    {
        using var s = await CreateAsync(database);
        var term = await s.AddSemesterAsync("20852");
        var other = await s.AddStudentAsync("02");
        await s.SqlAsync<int>("""
            INSERT INTO student_semesters (student_id, semester_id, average_score, earned_credits, warning_level)
            VALUES (@first,@term,8.22,80,0), (@other,@term,3.12,50,3); SELECT 1
            """, ("first", s.StudentId), ("other", other), ("term", term));
        var course = await s.AddCourseAsync();
        await s.AddResultAsync(term, course, other, "L01", 3.15m, false);
        var previous = await s.AddSemesterAsync("20841");
        await s.AddResultAsync(previous, course, other, "L02", 7.45m, true);
        await s.WriteAsync(s.Form("COUNSELLING", student: other));
        var list = $"{BasePath}/students?classId={s.ClassId}&semesterId={term}";
        var detail = $"{BasePath}/students/{other}";
        foreach (var browser in new[] { s.Dean, s.Vice, s.Secretary, s.Lecturer })
        {
            var page = await GetAsync(browser, list + "&pageSize=1");
            Assert.Equal(2, page.GetProperty("total").GetInt64());
            Assert.Equal(other, page.GetProperty("items")[0].GetProperty("id").GetGuid());
            var warned = await GetAsync(browser, list + "&warned=true");
            Assert.Single(warned.GetProperty("items").EnumerateArray());
            Assert.Equal(2, warned.GetProperty("counts").GetProperty("students").GetInt64());
            Assert.Equal(3.12m, (await GetAsync(browser, detail)).GetProperty("semesters")[0].GetProperty("averageScore").GetDecimal());
        }
        var failed = await GetAsync(s.Lecturer, $"{BasePath}/students?failed=true");
        Assert.Equal(term, failed.GetProperty("semester").GetProperty("id").GetGuid());
        var row = Assert.Single(failed.GetProperty("items").EnumerateArray());
        Assert.Equal(1, row.GetProperty("failedCourses").GetInt64());
        Assert.Equal(EOfficeScenario.Date(s.Today), row.GetProperty("lastCounselledOn").GetString());
        var terms = (await GetAsync(s.Dean, detail)).GetProperty("semesters");
        Assert.Equal(2, terms.GetArrayLength());
        Assert.Equal(term, terms[0].GetProperty("semester").GetProperty("id").GetGuid());
        Assert.Equal(3.15m, terms[0].GetProperty("results")[0].GetProperty("score").GetDecimal());
        Assert.Equal(JsonValueKind.Null, terms[1].GetProperty("averageScore").ValueKind);
        Assert.True(terms[1].GetProperty("results")[0].GetProperty("passed").GetBoolean());
        foreach (var browser in new[] { database.Admin, s.Head })
        {
            Assert.Equal(HttpStatusCode.Forbidden, await StatusAsync(browser, list));
            Assert.Equal(HttpStatusCode.Forbidden, await StatusAsync(browser, detail));
        }
        var (_, otherDean) = await s.PersonAsync("Dean", faculty: database.OtherFaculty);
        foreach (var browser in new[] { s.Past, s.Future, otherDean })
        {
            Assert.Equal(HttpStatusCode.NotFound, await StatusAsync(browser, detail));
            Assert.Equal(0, (await GetAsync(browser, list)).GetProperty("total").GetInt64());
        }
        var (_, vice) = await s.PersonAsync("ViceDean", portfolio: "facilities");
        Assert.Equal(HttpStatusCode.Forbidden, await StatusAsync(vice, detail));
        var missing = await s.AddStudentAsync("03");
        var absent = (await GetAsync(s.Lecturer, list)).GetProperty("items").EnumerateArray()
            .Single(row => row.GetProperty("id").GetGuid() == missing);
        Assert.Equal(JsonValueKind.Null, absent.GetProperty("warningLevel").ValueKind);
        await s.SqlAsync<int>("UPDATE students SET class_id=@class WHERE id=@student; SELECT 1", ("class", s.EmptyClass), ("student", other));
        var moved = await GetAsync(s.Dean, $"{BasePath}/students?classId={s.EmptyClass}&semesterId={term}");
        Assert.Equal(EOfficeScenario.Date(s.Today), Assert.Single(moved.GetProperty("items").EnumerateArray()).GetProperty("lastCounselledOn").GetString());
    }
}
