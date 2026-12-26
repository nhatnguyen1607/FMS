using System.Net;
using System.Text.Json;
using static Fms.Api.Tests.AdvisingScenario;

namespace Fms.Api.Tests;

public sealed class ClassOverviewTests(DatabaseFixture database)
{
    [Fact]
    public async Task Warned_classes_are_sorted_by_student_count_and_hidden_from_admin()
    {
        using var s = await CreateAsync(database);
        var term = await s.AddSemesterAsync("20849");
        var first = await s.AddStudentAsync("02");
        var second = await s.AddStudentAsync("03");
        await s.SqlAsync<int>("""
            UPDATE students SET class_id=@other WHERE id IN (@first,@second);
            INSERT INTO student_semesters (student_id, semester_id, average_score, earned_credits, warning_level)
            SELECT id,@term,4,5,1 FROM students WHERE id IN (@first,@second,@student);
            SELECT 1
            """, ("other", s.EmptyClass), ("first", first), ("second", second), ("student", s.StudentId), ("term", term));
        var path = $"{BasePath}/classes?semesterId={term}&facultyId={s.Faculty}";
        var all = await GetAsync(s.Dean, path);
        Assert.Equal(s.ClassId, all.GetProperty("items")[0].GetProperty("id").GetGuid());
        var page = await GetAsync(s.Dean, path + "&warned=true");
        Assert.Equal(2, page.GetProperty("total").GetInt32());
        Assert.Equal(s.EmptyClass, page.GetProperty("items")[0].GetProperty("id").GetGuid());
        Assert.Equal(3, page.GetProperty("counts").GetProperty("warned").GetInt32());
        Assert.Equal(2, page.GetProperty("counts").GetProperty("warnedClasses").GetInt32());
        var head = await GetAsync(s.Head, path + "&warned=true");
        Assert.Equal(1, head.GetProperty("counts").GetProperty("warned").GetInt32());
        var hidden = (await GetAsync(database.Admin, path)).GetProperty("counts");
        Assert.Equal(JsonValueKind.Null, hidden.GetProperty("warned").ValueKind);
        Assert.Equal(JsonValueKind.Null, hidden.GetProperty("warnedClasses").ValueKind);
        Assert.Equal(HttpStatusCode.Forbidden, await StatusAsync(database.Admin, path + "&warned=true"));
        Assert.Equal(HttpStatusCode.BadRequest, await StatusAsync(s.Dean, path + "&warned=yes"));
    }

    [Fact]
    public async Task Read_scopes_follow_the_current_adviser_and_the_active_role()
    {
        using var s = await CreateAsync(database);
        var term = await s.AddSemesterAsync("20857");
        var course = await s.AddCourseAsync();
        await s.AddResultAsync(term, course, s.StudentId, "A", 1.23m, false);
        var entry = await s.WriteAsync(pdf: ThesisScenario.Pdf());
        var otherDepartment = await database.CreateDepartmentAsync(s.Faculty);
        var path = $"{BasePath}/classes/{s.ClassId}";
        var (_, otherHead) = await s.PersonAsync("DepartmentHead", department: otherDepartment);
        var (_, otherDean) = await s.PersonAsync("Dean", faculty: database.OtherFaculty);
        var (_, vice) = await s.PersonAsync("ViceDean", portfolio: "research");
        using var anonymous = database.CreateBrowser();
        (HttpClient Browser, string[] Rights)[] roles =
        [
            (database.Admin, ["lists", "class"]),
            (s.Dean, ["lists", "class", "students", "student", "grades", "course", "departments", "export"]),
            (s.Secretary, ["lists", "class", "students", "student", "grades", "course", "departments", "export"]),
            (s.Vice, ["lists", "class", "students", "student", "grades", "course", "departments"]),
            (s.Head, ["lists", "class", "grades", "course"]),
            (s.Lecturer, ["lists", "class", "students", "student", "write"]),
            (s.Past, ["lists", "students"]),
            (s.Future, ["lists", "students"]),
            (otherHead, ["lists", "grades"]),
            (otherDean, ["lists", "students", "grades", "departments", "export"]),
            (vice, [])
        ];
        (string Path, string Right, string? Scope)[] reads =
        [
            ($"{BasePath}/classes?search={s.Code}", "lists", null),
            ($"{BasePath}/classes/options", "lists", null),
            (path, "class", "lists"),
            ($"{path}/students?search=01", "write", null),
            ($"{BasePath}/scholarships", "students", null),
            ($"{BasePath}/students?classId={s.ClassId}", "students", null),
            ($"{BasePath}/students/{s.StudentId}", "student", "students"),
            ($"{BasePath}/grades?semesterId={term}", "grades", null),
            ($"{BasePath}/grades/{course}?semesterId={term}", "course", "grades"),
            ($"{BasePath}/departments", "departments", null),
            ($"{Entries}?classId={s.ClassId}", "lists", null),
            ($"{Entries}/{entry}", "class", "lists"),
            ($"{Entries}/{entry}/file", "class", "lists"),
            ($"{Entries}/export?classId={s.ClassId}", "export", null)
        ];
        foreach (var (url, right, scope) in reads)
        {
            Assert.Equal(HttpStatusCode.Unauthorized, await StatusAsync(anonymous, url));
            foreach (var (browser, rights) in roles)
            {
                var expected = rights.Contains(right) ? HttpStatusCode.OK :
                    scope is not null && rights.Contains(scope) ? HttpStatusCode.NotFound : HttpStatusCode.Forbidden;
                using var response = await browser.GetAsync(url, Cancel);
                Assert.Equal(expected, response.StatusCode);
                Assert.True(response.Headers.CacheControl?.NoStore);
                if (response.Content.Headers.ContentType?.MediaType != "application/json") continue;
                var json = await response.Content.ReadAsStringAsync(Cancel);
                if (!rights.Contains("student") && right is "student" or "students" or "lists" or "class")
                {
                    Assert.DoesNotContain("averageScore", json);
                    Assert.DoesNotContain("warningLevel", json);
                    Assert.DoesNotContain("\"score\"", json);
                }
                if (right == "lists" && !rights.Contains("class")) Assert.DoesNotContain(s.ClassId.ToString(), json);
            }
        }
        foreach (var (method, url) in new[] { (HttpMethod.Post, Entries), (HttpMethod.Put, $"{Entries}/{entry}") })
        {
            Assert.Equal(HttpStatusCode.Unauthorized, await DatabaseFixture.WriteAsync(anonymous, method, url));
            var form = s.Form(content: "Biên bản mới");
            form["version"] = await LabScenario.VersionAsync(s.Lecturer, $"{Entries}/{entry}");
            Assert.Equal(HttpStatusCode.BadRequest,
                (await EOfficeScenario.SendAsync(s.Lecturer, method, url, form, includeHeader: false)).Status);
            foreach (var (browser, rights) in roles)
            {
                var expected = rights.Contains("write") ? (method == HttpMethod.Post ? HttpStatusCode.OK : HttpStatusCode.NoContent)
                    : browser == s.Past || browser == s.Future ? HttpStatusCode.NotFound : HttpStatusCode.Forbidden;
                Assert.Equal(expected, (await EOfficeScenario.SendAsync(browser, method, url, form)).Status);
            }
        }
        var options = await GetAsync(s.Lecturer, $"{BasePath}/classes/options");
        Assert.Equal(s.ClassId, Assert.Single(options.EnumerateArray()).GetProperty("id").GetGuid());
        var detail = await GetAsync(s.Lecturer, path);
        Assert.True(detail.GetProperty("actions").GetProperty("canWrite").GetBoolean());
        Assert.Equal(3, detail.GetProperty("advisers").GetArrayLength());
        Assert.Equal(s.AdviserId, detail.GetProperty("advisers")[1].GetProperty("id").GetGuid());
        var second = await GetAsync(s.Dean, $"{BasePath}/classes?search={s.Code}&page=2&pageSize=1");
        Assert.Equal(s.EmptyClass, second.GetProperty("items")[0].GetProperty("id").GetGuid());
        Assert.Equal(2, second.GetProperty("total").GetInt64());
        var without = await GetAsync(database.Admin, $"{BasePath}/classes?facultyId={s.Faculty}&withoutAdviser=true");
        Assert.Equal(s.EmptyClass, Assert.Single(without.GetProperty("items").EnumerateArray()).GetProperty("id").GetGuid());
        var with = await GetAsync(database.Admin, $"{BasePath}/classes?facultyId={s.Faculty}&withoutAdviser=false");
        Assert.Equal(s.ClassId, Assert.Single(with.GetProperty("items").EnumerateArray()).GetProperty("id").GetGuid());
        Assert.Equal(1, with.GetProperty("total").GetInt64());
        for (var i = 0; i < 21; i++) await s.AddStudentAsync($"P{i}");
        Assert.Equal(20, (await GetAsync(s.Lecturer, $"{path}/students")).GetArrayLength());
        Assert.Equal(1, second.GetProperty("counts").GetProperty("withoutAdviser").GetInt64());
    }

    [Fact]
    public async Task Unknown_filter_values_are_refused_instead_of_ignored()
    {
        using var s = await CreateAsync(database);
        foreach (var path in new[] { "classes?withoutAdviser=maybe", "classes?semesterId=x", $"classes/{s.ClassId}?semesterId=x",
            "students?warned=maybe", "students?classId=x", "grades?highFailure=maybe", "entries?kind=INVALID", "entries?from=2026-02-30",
            "entries?from=2026-02-02&to=2026-02-01", "entries/export?kind=INVALID" })
            Assert.Equal(HttpStatusCode.BadRequest, await StatusAsync(s.Dean, $"{BasePath}/{path}"));
        foreach (var path in new[] { "classes", "students", "grades" })
            Assert.Equal(HttpStatusCode.NotFound, await StatusAsync(s.Dean, $"{BasePath}/{path}?semesterId={Guid.NewGuid()}"));
    }

    [Fact]
    public async Task Warnings_distinguish_missing_hidden_and_zero_and_counselling_uses_the_selected_semester()
    {
        using var s = await CreateAsync(database);
        var semester = await s.AddSemesterAsync("20851");
        var path = $"{BasePath}/classes/{s.ClassId}?semesterId={semester}";
        Assert.True((await GetAsync(s.Lecturer, path)).GetProperty("warningsMissing").GetBoolean());
        await s.SqlAsync<int>("""
            INSERT INTO student_semesters (student_id, semester_id, average_score, earned_credits)
            VALUES (@student, @semester, 8.22, 10); SELECT 1
            """, ("student", s.StudentId), ("semester", semester));
        Assert.Equal(0, (await GetAsync(s.Lecturer, path)).GetProperty("warnings").GetProperty("warned").GetInt64());
        await s.SqlAsync<int>("UPDATE student_semesters SET warning_level=2 WHERE semester_id=@id; SELECT 1", ("id", semester));
        var unflagged = await s.AddStudentAsync("02");
        var moved = await s.AddStudentAsync("03");
        await s.WriteAsync(s.Form("COUNSELLING", s.Today.AddDays(-4), student: s.StudentId));
        await s.WriteAsync(s.Form("COUNSELLING", s.Today.AddDays(-21), student: s.StudentId));
        await s.WriteAsync(s.Form("COUNSELLING", s.Today.AddDays(-6), student: moved));
        await s.SqlAsync<int>("UPDATE students SET class_id=@class WHERE id=@id; SELECT 1", ("class", s.EmptyClass), ("id", moved));
        Assert.Equal(0, (await GetAsync(s.Lecturer, path)).GetProperty("counselled").GetInt64());
        var other = await GetAsync(s.Dean, $"{BasePath}/classes/{s.EmptyClass}?semesterId={semester}");
        Assert.Equal(0, other.GetProperty("counselled").GetInt64());
        await s.WriteAsync(s.Form("COUNSELLING", s.Today.AddDays(-20), student: unflagged));
        Assert.Equal(1, (await GetAsync(s.Lecturer, path)).GetProperty("counselled").GetInt64());
        await s.WriteAsync(s.Form("COUNSELLING", s.Today.AddDays(-5), student: unflagged));
        await s.WriteAsync(s.Form(day: s.Today.AddDays(-5)));
        var later = await s.AddSemesterAsync("20858");
        var fallback = (await GetAsync(s.Lecturer, $"{BasePath}/classes/{s.ClassId}?semesterId={later}")).GetProperty("warnings");
        Assert.Equal(semester, fallback.GetProperty("semester").GetProperty("id").GetGuid());
        foreach (var browser in new[] { database.Admin, s.Head, s.Lecturer, s.Secretary, s.Dean, s.Vice })
        {
            var list = await GetAsync(browser, $"{BasePath}/classes?search={s.Code}&semesterId={semester}");
            foreach (var item in new[] { list.GetProperty("items")[0], await GetAsync(browser, path) })
            {
                Assert.Equal(1, item.GetProperty("meetings").GetInt64());
                Assert.Equal(1, item.GetProperty("counselled").GetInt64());
                Assert.False(item.GetProperty("warningsMissing").GetBoolean());
                var warnings = item.GetProperty("warnings");
                if (browser == database.Admin) Assert.Equal(JsonValueKind.Null, warnings.ValueKind);
                else
                {
                    Assert.Equal(1, warnings.GetProperty("warned").GetInt64());
                    Assert.Equal(semester, warnings.GetProperty("semester").GetProperty("id").GetGuid());
                    Assert.Equal(new[] { "semester", "warned" }, warnings.EnumerateObject().Select(p => p.Name).Order());
                }
            }
        }
    }
}
