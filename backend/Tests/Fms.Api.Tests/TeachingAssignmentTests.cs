using System.Net;
using System.Text.Json;
using static Fms.Api.Tests.TeachingScenario;

namespace Fms.Api.Tests;

public sealed class TeachingAssignmentTests(DatabaseFixture database)
{
    [Fact]
    public async Task Clash_with_a_class_of_another_department_is_refused_with_class_and_room()
    {
        var school = await TeachingScenario.CreateAsync(database);
        var lecturer = await school.AddLecturerAsync();
        var code = $"K{Guid.NewGuid():N}"[..10];
        var taught = await school.AddSectionAsync(school.Section(code, weekday: 2, first: 1, last: 3, room: "V.A205", course: school.OtherCourse), school.OtherPlan);
        Assert.Equal((HttpStatusCode.NoContent, null), await AssignAsync(school.OtherHead, taught, lecturer));

        var clashing = await school.AddSectionAsync(school.Section(weekday: 2, first: 3, last: 5));
        var (status, detail) = await AssignAsync(school.Head, clashing, lecturer);
        Assert.Equal(HttpStatusCode.Conflict, status);
        Assert.Equal($"GV đã có lịch dạy lớp {code} tại phòng V.A205 (Thứ 3, tiết 1–3).", detail);
        var candidate = (await GetAsync(school.Head, $"{SectionsPath}/{clashing}/candidates")).EnumerateArray()
            .Single(item => item.GetProperty("id").GetGuid() == lecturer);
        Assert.Equal(code, candidate.GetProperty("clash").GetProperty("classCode").GetString());

        var next = await school.AddSectionAsync(school.Section(weekday: 2, first: 4, last: 5));
        Assert.Equal((HttpStatusCode.NoContent, null), await AssignAsync(school.Head, next, lecturer));
    }

    [Fact]
    public async Task Two_departments_that_assign_at_once_cannot_double_book_a_lecturer()
    {
        var school = await TeachingScenario.CreateAsync(database);
        for (var round = 1; round <= 5; round++)
        {
            var lecturer = await school.AddLecturerAsync();
            var own = await school.AddSectionAsync(school.Section(weekday: round));
            var other = await school.AddSectionAsync(school.Section(weekday: round, course: school.OtherCourse), school.OtherPlan);

            var answers = await Task.WhenAll(AssignAsync(school.Head, own, lecturer), AssignAsync(school.OtherHead, other, lecturer));

            Assert.Equal([HttpStatusCode.NoContent, HttpStatusCode.Conflict], answers.Select(answer => answer.Status).Order());
        }
    }

    [Fact]
    public async Task Moving_a_taught_class_into_a_clash_is_refused_and_changes_nothing()
    {
        var school = await TeachingScenario.CreateAsync(database);
        var lecturer = await school.AddLecturerAsync();
        var first = await school.AddSectionAsync(school.Section(weekday: 1));
        var second = await school.AddSectionAsync(school.Section(weekday: 2));
        await AssignAsync(school.Head, first, lecturer);
        await AssignAsync(school.Head, second, lecturer);

        Assert.Equal(HttpStatusCode.Conflict,
            (await WriteAsync(school.Secretary, HttpMethod.Put, $"{SectionsPath}/{second}", school.Section(weekday: 1))).Status);

        var session = (await school.ReadSectionAsync(school.Head, second)).GetProperty("sessions")[0];
        Assert.Equal(2, session.GetProperty("weekday").GetInt32());
    }

    [Fact]
    public async Task Class_code_is_unique_across_the_departments_of_a_semester()
    {
        var school = await TeachingScenario.CreateAsync(database);
        var code = $"K{Guid.NewGuid():N}"[..10];
        await school.AddSectionAsync(school.Section(code));

        Assert.Equal(HttpStatusCode.Conflict, (await WriteAsync(school.Secretary, HttpMethod.Post,
            $"{PlansPath}/{school.OtherPlan}/sections", school.Section(code, course: school.OtherCourse))).Status);
        Assert.Equal(HttpStatusCode.BadRequest, (await WriteAsync(school.Secretary, HttpMethod.Post,
            $"{PlansPath}/{school.OtherPlan}/sections", school.Section(course: school.Course))).Status);
    }

    [Fact]
    public async Task Sessions_that_overlap_or_are_incomplete_are_refused()
    {
        var school = await TeachingScenario.CreateAsync(database);
        static object Session(int weekday, int first, int last, string? room = "A1") => new { weekday, firstPeriod = first, lastPeriod = last, room };
        object[][] wrong = [[], [Session(8, 1, 2)], [Session(1, 3, 2)], [Session(1, 1, 2, " ")], [Session(1, 1, 3), Session(1, 3, 4)]];

        foreach (var sessions in wrong)
            Assert.Equal(HttpStatusCode.BadRequest, (await WriteAsync(school.Secretary, HttpMethod.Post, $"{PlansPath}/{school.Plan}/sections",
                new { courseId = school.Course, classCode = "WRONG", studentCount = 1, language = "VI", classType = "CLC", sessions })).Status);
    }

    [Fact]
    public async Task Lecturer_outside_the_major_is_a_warning_and_not_a_block()
    {
        var school = await TeachingScenario.CreateAsync(database);
        var (major, otherMajor) = (await school.AddMajorAsync(), await school.AddMajorAsync());
        var (fitting, foreign, unknown) = (await school.AddLecturerAsync(), await school.AddLecturerAsync(), await school.AddLecturerAsync());
        await school.ApproveMajorAsync(fitting, major);
        await school.ApproveMajorAsync(foreign, otherMajor);
        var section = await school.AddSectionAsync(school.Section(course: await school.AddCourseAsync(school.Department, major)));

        foreach (var (lecturer, fit, warnings) in new[] { (fitting, "MATCH", 0), (foreign, "MISMATCH", 1), (unknown, "UNKNOWN", 0) })
        {
            Assert.Equal((HttpStatusCode.NoContent, null), await AssignAsync(school.Head, section, lecturer));
            var plan = await school.ReadPlanAsync(school.Head);
            Assert.Equal(fit, plan.GetProperty("sections")[0].GetProperty("lecturer").GetProperty("majorFit").GetString());
            Assert.Equal(warnings, plan.GetProperty("totals").GetProperty("warnings").GetInt32());
        }
    }

    [Fact]
    public async Task Missing_coefficients_give_no_hours_and_no_overload()
    {
        var school = await TeachingScenario.CreateAsync(database);
        var lecturer = await school.AddLecturerAsync();
        await school.SetQuotaAsync(lecturer, 1);
        var section = await school.AddSectionAsync(school.Section());
        await AssignAsync(school.Head, section, lecturer);

        var plan = await school.ReadPlanAsync(school.Head);
        Assert.Equal(JsonValueKind.Null, plan.GetProperty("totals").GetProperty("hours").ValueKind);
        Assert.Equal(JsonValueKind.Null, plan.GetProperty("sections")[0].GetProperty("convertedHours").ValueKind);
        Assert.False(plan.GetProperty("sections")[0].GetProperty("lecturer").GetProperty("overloaded").GetBoolean());
    }

    [Fact]
    public async Task More_than_150_percent_needs_a_reason_before_the_plan_is_submitted()
    {
        var school = await TeachingScenario.CreateAsync(database);
        await school.ConfigureHoursAsync();
        var lecturer = await school.AddLecturerAsync();
        await school.SetQuotaAsync(lecturer, 30);
        var section = await school.AddSectionAsync(school.Section(weekday: 1));
        await AssignAsync(school.Head, section, lecturer);
        // 45 of 30 hours is exactly 150%.
        Assert.False((await school.ReadSectionAsync(school.Head, section)).GetProperty("lecturer").GetProperty("overloaded").GetBoolean());

        await AssignAsync(school.Head, await school.AddSectionAsync(school.Section(weekday: 2)), lecturer);
        Assert.True((await school.ReadSectionAsync(school.Head, section)).GetProperty("lecturer").GetProperty("overloaded").GetBoolean());
        var (status, detail) = await school.MoveAsync(school.Head, "submit");
        Assert.Equal(HttpStatusCode.Conflict, status);
        Assert.Contains("150%", detail);

        Assert.Equal(HttpStatusCode.BadRequest, (await AssignAsync(school.Head, section, lecturer, "x")).Status);
        Assert.Equal((HttpStatusCode.NoContent, null), await AssignAsync(school.Head, section, lecturer, "Thiếu giảng viên đúng chuyên môn."));
        Assert.Equal((HttpStatusCode.NoContent, null), await school.MoveAsync(school.Head, "submit"));
    }

    [Fact]
    public async Task Only_an_active_lecturer_of_the_faculty_can_be_assigned_and_a_lecturer_can_be_taken_away()
    {
        var school = await TeachingScenario.CreateAsync(database);
        var section = await school.AddSectionAsync(school.Section());
        var lecturer = await school.AddLecturerAsync();

        foreach (var wrong in new[] { database.UserFor("Lecturer"), await school.AddPersonAsync("Secretary"), Guid.NewGuid() })
            Assert.Equal(HttpStatusCode.BadRequest, (await AssignAsync(school.Head, section, wrong)).Status);
        await AssignAsync(school.Head, section, lecturer);
        await AssignAsync(school.Head, section, null);

        Assert.Equal(JsonValueKind.Null, (await school.ReadSectionAsync(school.Head, section)).GetProperty("lecturer").ValueKind);
        Assert.Equal(["course_section.created", "course_section.assigned", "course_section.assigned"],
            (await database.ReadHistoryAsync(section)).Select(row => row.Action));
    }
}
