using System.Net;
using System.Text.Json;
using static Fms.Api.Tests.AdvisingScenario;

namespace Fms.Api.Tests;

public sealed class ScholarshipTests(DatabaseFixture database)
{
    private const string Path = BasePath + "/scholarships";

    [Fact]
    public async Task Semester_choices_and_file_order_follow_the_scope_before_filters()
    {
        using var s = await CreateAsync(database);
        var first = await s.AddSemesterAsync("20752");
        var latest = await s.AddSemesterAsync("20753");
        var other = await s.AddStudentAsync("02");
        await s.SqlAsync<int>("""
            UPDATE students SET class_id=@class WHERE id=@other;
            UPDATE students SET full_name='Mai Anh', study_status='GRADUATED', status_decided_on=@day,
                status_semester_id=@first WHERE id=@student;
            INSERT INTO scholarship_awards (semester_id, student_id, position, cohort, program, number,
                class_code, average_score, conduct_score, rank, note) VALUES
                (@first,@student,2,2023,'Kỹ sư',1,'Trước',8.25,90,'Giỏi',NULL),
                (@first,@other,1,2022,'Cử nhân',2,'Lớp A',7,86,'Khá','Ghi chú'),
                (@latest,@other,1,2022,'Cử nhân',1,'Lớp B',8,90,'Giỏi',NULL);
            SELECT 1
            """, ("class", s.EmptyClass), ("student", s.StudentId), ("other", other), ("day", s.Today),
            ("first", first), ("latest", latest));
        var url = $"{Path}?semesterId={first}";
        foreach (var browser in new[] { s.Dean, s.Secretary, s.Vice })
        {
            Assert.Equal(latest, (await GetAsync(browser, Path)).GetProperty("semester").GetProperty("id").GetGuid());
            var items = (await GetAsync(browser, url)).GetProperty("items");
            Assert.Equal(other, Student(items[0]));
            Assert.Equal("Ghi chú", items[0].GetProperty("note").GetString());
            Assert.Equal(s.StudentId, Student(items[1]));
        }
        var own = await GetAsync(s.Lecturer, Path);
        Assert.Equal(first, own.GetProperty("semester").GetProperty("id").GetGuid());
        Assert.Equal(1, own.GetProperty("counts").GetProperty("students").GetInt64());
        Assert.Equal("Giỏi", Assert.Single(own.GetProperty("choices").GetProperty("ranks").EnumerateArray()).GetString());
        var award = Assert.Single(own.GetProperty("items").EnumerateArray());
        Assert.Equal(s.StudentId, Student(award));
        Assert.Equal("Trước", award.GetProperty("classCode").GetString());
        Assert.Equal("Kỹ sư", award.GetProperty("program").GetString());
        Assert.Equal(1, award.GetProperty("number").GetInt32());
        Assert.Equal(8.25m, award.GetProperty("averageScore").GetDecimal());
        Assert.Equal(90, award.GetProperty("conductScore").GetInt32());
        Assert.Equal(JsonValueKind.Null, award.GetProperty("note").ValueKind);
        Assert.Equal(0, (await GetAsync(s.Lecturer, $"{url}&classId={s.EmptyClass}")).GetProperty("total").GetInt64());
        foreach (var filter in new[] { $"classId={s.ClassId}", "cohort=2023", "rank=Giỏi", "search=mai", $"search={s.Code[..15]}01" })
        {
            var page = await GetAsync(s.Dean, $"{url}&{filter}");
            Assert.Equal(1, page.GetProperty("total").GetInt64());
            Assert.Equal(s.StudentId, Student(Assert.Single(page.GetProperty("items").EnumerateArray())));
            Assert.Equal(2, page.GetProperty("counts").GetProperty("students").GetInt64());
            var choices = page.GetProperty("choices");
            Assert.Equal(new[] { 2022, 2023 }, choices.GetProperty("cohorts").EnumerateArray().Select(x => x.GetInt32()));
            Assert.Equal(new[] { "Giỏi", "Khá" }, choices.GetProperty("ranks").EnumerateArray().Select(x => x.GetString()).Order());
        }
        var second = await GetAsync(s.Dean, $"{url}&page=2&pageSize=1");
        Assert.Equal(2, second.GetProperty("total").GetInt64());
        Assert.Equal(s.StudentId, Student(Assert.Single(second.GetProperty("items").EnumerateArray())));
        var (_, dean) = await s.PersonAsync("Dean", faculty: database.OtherFaculty);
        foreach (var browser in new[] { s.Past, s.Future, dean })
        {
            var empty = await GetAsync(browser, Path);
            Assert.Equal(JsonValueKind.Null, empty.GetProperty("semester").ValueKind);
            Assert.Empty(empty.GetProperty("choices").GetProperty("ranks").EnumerateArray());
            Assert.Equal(0, (await GetAsync(browser, url)).GetProperty("total").GetInt64());
        }
    }

    private static Guid Student(JsonElement award) => award.GetProperty("student").GetProperty("id").GetGuid();

    [Fact]
    public async Task Invalid_filters_and_unknown_semesters_are_refused()
    {
        using var s = await CreateAsync(database);
        var (_, vice) = await s.PersonAsync("ViceDean", portfolio: "facilities");
        Assert.Equal(HttpStatusCode.Forbidden, await StatusAsync(vice, Path));
        foreach (var filter in new[] { "semesterId=x", "classId=x", "cohort=1999", "cohort=2101", "cohort=x",
            "rank=" + new string('a', 51), "search=" + new string('a', 101), "page=0", "pageSize=101" })
            Assert.Equal(HttpStatusCode.BadRequest, await StatusAsync(s.Dean, $"{Path}?{filter}"));
        Assert.Equal(HttpStatusCode.NotFound, await StatusAsync(s.Dean, $"{Path}?semesterId={Guid.NewGuid()}"));
    }
}
