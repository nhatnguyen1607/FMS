using System.Net;
using System.Text.Json;
using static Fms.Api.Tests.AdvisingScenario;

namespace Fms.Api.Tests;

public sealed class GradeDistributionTests(DatabaseFixture database)
{
    [Fact]
    public async Task Alerts_choose_each_departments_latest_results_before_filtering_and_paging()
    {
        using var s = await CreateAsync(database);
        var older = await s.AddSemesterAsync("20831");
        var newer = await s.AddSemesterAsync("20832");
        var course = await s.AddCourseAsync();
        var other = await s.AddCourseAsync(s.Code + "B");
        var department = await database.CreateDepartmentAsync(s.Faculty);
        await s.SqlAsync<Guid>("UPDATE courses SET department_id=@department WHERE id=@id RETURNING id",
            ("department", department), ("id", other));
        await s.AddResultAsync(older, course, s.StudentId, "A", 1, false);
        await s.AddResultAsync(older, course, await s.AddStudentAsync("02"), "A", 7, true);
        await s.AddResultAsync(older, other, s.StudentId, "B", 1, false);
        await s.AddResultAsync(newer, other, s.StudentId, "B", 8, true);
        await s.AddResultAsync(older, await s.AddCourseAsync(s.Code + "C"), s.StudentId, "C", 1, false);
        await s.AddResultAsync(older, await s.AddCourseAsync(s.Code + "D"), s.StudentId, "D", 1, false);

        const string path = BasePath + "/grades/alerts";
        var page = await GetAsync(s.Dean, path);
        Assert.Equal(3, page.GetProperty("total").GetInt32());
        Assert.Equal(1, page.GetProperty("semesters").GetInt32());
        Assert.Equal(2, page.GetProperty("items").GetArrayLength());
        Assert.Equal(100m, page.GetProperty("items")[0].GetProperty("failureRate").GetDecimal());
        var all = await GetAsync(s.Vice, path + "?pageSize=10");
        Assert.Equal(course, all.GetProperty("items")[2].GetProperty("id").GetGuid());
        var item = Assert.Single((await GetAsync(s.Head, path)).GetProperty("items").EnumerateArray());
        Assert.Equal(older, item.GetProperty("semester").GetProperty("id").GetGuid());
        Assert.Equal(50m, item.GetProperty("failureRate").GetDecimal());
        Assert.Equal(HttpStatusCode.BadRequest, await StatusAsync(s.Secretary, path + "?pageSize=11"));
        Assert.Equal(HttpStatusCode.Forbidden, await StatusAsync(s.Lecturer, path));

        await s.AddResultAsync(newer, other, await s.AddStudentAsync("03"), "B", 1, false);
        page = await GetAsync(s.Dean, path);
        Assert.Equal((4, 2), (page.GetProperty("total").GetInt32(), page.GetProperty("semesters").GetInt32()));
    }

    [Fact]
    public async Task Single_failure_is_hidden_in_course_detail_list_counts_and_filter_for_the_head()
    {
        using var s = await CreateAsync(database);
        var term = await s.AddSemesterAsync("20856");
        var course = await s.AddCourseAsync();
        await s.AddResultAsync(term, course, s.StudentId, "A", 1.23m, false);
        var head = s.Head;
        var path = $"{BasePath}/grades?semesterId={term}&search={s.Code}";
        var page = await GetAsync(head, path);
        Assert.Equal(0, page.GetProperty("counts").GetProperty("highFailure").GetInt64());
        var detail = await GetAsync(head, $"{BasePath}/grades/{course}?semesterId={term}");
        foreach (var row in new[] { page.GetProperty("items")[0], detail, detail.GetProperty("sections")[0] })
        {
            Assert.Equal(1, row.GetProperty("results").GetInt64());
            foreach (var field in new[] { "average", "failed", "failedPercent", "buckets", "highFailure" })
                Assert.Equal(JsonValueKind.Null, row.GetProperty(field).ValueKind);
        }
        var filtered = await GetAsync(head, path + "&highFailure=true");
        Assert.Equal(0, filtered.GetProperty("total").GetInt64());
        Assert.Empty(filtered.GetProperty("items").EnumerateArray());
        var dean = await GetAsync(s.Dean, path + "&highFailure=true");
        Assert.True(dean.GetProperty("items")[0].GetProperty("highFailure").GetBoolean());
    }

    [Fact]
    public async Task A_course_opens_in_its_own_newest_semester_even_when_another_course_has_newer_results()
    {
        using var s = await CreateAsync(database);
        var older = await s.AddSemesterAsync("20842");
        var newer = await s.AddSemesterAsync("20859");
        var course = await s.AddCourseAsync();
        await s.AddResultAsync(older, course, s.StudentId, "A", 7, true);
        await s.AddResultAsync(newer, await s.AddCourseAsync(s.Code + "Z"), s.StudentId, "A", 7, true);
        foreach (var browser in new[] { s.Dean, s.Head })
            Assert.Equal(older, (await GetAsync(browser, $"{BasePath}/grades/{course}")).GetProperty("semester").GetProperty("id").GetGuid());
    }

    [Fact]
    public async Task Aggregates_use_exact_thresholds_and_suppress_single_results_for_department_heads()
    {
        using var s = await CreateAsync(database);
        var term = await s.AddSemesterAsync("20853");
        var course = await s.AddCourseAsync();
        decimal[] scores = [0, 8.99m, 9, 10, 5, 5, 5, 5, 5, 5];
        for (var index = 0; index < scores.Length; index++)
        {
            var student = index == 0 ? s.StudentId : await s.AddStudentAsync($"G{index}");
            await s.AddResultAsync(term, course, student, index == 0 ? "A" : "B", scores[index], index >= 3);
        }
        var path = $"{BasePath}/grades/{course}?semesterId={term}";
        var head = s.Head;
        var overview = await GetAsync(head, path);
        Assert.False(overview.GetProperty("highFailure").GetBoolean());
        Assert.Equal(30m, overview.GetProperty("failedPercent").GetDecimal());
        var buckets = overview.GetProperty("buckets");
        Assert.Equal(1, buckets[0].GetInt64());
        Assert.Equal(1, buckets[8].GetInt64());
        Assert.Equal(2, buckets[9].GetInt64());
        // Section B alone would tell the single grade of section A, as the total minus B.
        foreach (var section in overview.GetProperty("sections").EnumerateArray())
            foreach (var field in new[] { "average", "failed", "failedPercent", "buckets", "highFailure" })
                Assert.Equal(JsonValueKind.Null, section.GetProperty(field).ValueKind);
        Assert.Equal(0, (await GetAsync(s.Dean, path)).GetProperty("sections")[0].GetProperty("average").GetDecimal());
        // 61/203 exceeds 30% but rounds to 30.0%.
        await s.SqlAsync<int>("""
            WITH extra AS (
                INSERT INTO students (faculty_id, student_code, full_name)
                SELECT @faculty, @prefix || n, 'Sinh viên' FROM generate_series(1,193) n
                RETURNING id
            )
            INSERT INTO course_results (semester_id, student_id, course_id, class_code, score, passed)
            SELECT @term,id,@course,'C',4,row_number() OVER ()>58 FROM extra;
            SELECT 1
            """, ("course", course), ("term", term), ("faculty", database.OtherFaculty), ("prefix", s.Code));
        var above = await GetAsync(head, path);
        Assert.True(above.GetProperty("highFailure").GetBoolean());
        Assert.Equal(30m, above.GetProperty("failedPercent").GetDecimal());
        Assert.Equal(203, above.GetProperty("results").GetInt64());
        var second = await s.AddCourseAsync(s.Code + "Z");
        await s.AddResultAsync(term, second, s.StudentId, "B", 9, true);
        var page = await GetAsync(s.Dean, $"{BasePath}/grades?departmentId={s.Department}&pageSize=1&page=2");
        Assert.Equal(term, page.GetProperty("semester").GetProperty("id").GetGuid());
        Assert.Equal(2, page.GetProperty("counts").GetProperty("courses").GetInt64());
        Assert.Equal(second, Assert.Single(page.GetProperty("items").EnumerateArray()).GetProperty("course").GetProperty("id").GetGuid());
        var list = $"{BasePath}/grades?semesterId={term}&search={s.Code}&highFailure=true";
        foreach (var browser in new[] { head, s.Dean, s.Vice, s.Secretary })
            Assert.Equal(1, (await GetAsync(browser, list)).GetProperty("total").GetInt64());
        foreach (var browser in new[] { database.Admin, s.Lecturer, s.Past, s.Future })
        {
            Assert.Equal(HttpStatusCode.Forbidden, await StatusAsync(browser, path));
            Assert.Equal(HttpStatusCode.Forbidden, await StatusAsync(browser, list));
        }
        var highest = await s.AddCourseAsync(s.Code + "ZZ");
        await s.AddResultAsync(term, highest, s.StudentId, "D", 1, false);
        var sorted = await GetAsync(s.Dean, list);
        Assert.Equal(2, sorted.GetProperty("total").GetInt32());
        Assert.Equal(highest, sorted.GetProperty("items")[0].GetProperty("course").GetProperty("id").GetGuid());
        var (_, otherHead) = await s.PersonAsync("DepartmentHead", department: await database.CreateDepartmentAsync(s.Faculty));
        Assert.Equal(HttpStatusCode.NotFound, await StatusAsync(otherHead, path));
        Assert.Equal(HttpStatusCode.Forbidden, await StatusAsync(head, $"{BasePath}/departments"));
        Assert.Equal(HttpStatusCode.OK, await StatusAsync(s.Dean, $"{BasePath}/departments"));
    }
}
