using System.Net;
using System.Text.Json;
using static Fms.Api.Tests.TeachingScenario;

namespace Fms.Api.Tests;

/// <summary>The training office changes its sections after the departments started to assign lecturers.</summary>
public sealed class SchoolSectionChangeTests(DatabaseFixture database)
{
    [Fact]
    public async Task A_term_without_received_sections_cannot_be_opened()
    {
        Assert.SkipUnless(database.IsAvailable, "Set FMS_TEST_DB to run the teaching tests.");
        var faculty = await database.CreateFacultyAsync();
        await database.CreateDepartmentAsync(faculty);
        using var secretary = database.SignIn(await database.CreateAccountAsync($"test-{Guid.NewGuid():N}", "Secretary", faculty));
        var semester = await database.ReadAsync<Guid>("SELECT id FROM semesters WHERE code='20261' AND @id IS NOT NULL", faculty);

        Assert.Equal((HttpStatusCode.Conflict, "Chưa nhận được dữ liệu lớp học phần của học kỳ này từ Phòng Đào tạo."),
            await WriteAsync(secretary, HttpMethod.Post, $"{PlansPath}/open", new { semesterId = semester }));
        Assert.Equal(0L, await database.ReadAsync<long>(
            "SELECT count(*) FROM teaching_plans p JOIN departments d ON d.id=p.department_id WHERE d.faculty_id=@id", faculty));
    }

    [Fact]
    public async Task Opening_copies_the_received_sections_of_the_own_department()
    {
        var school = await TeachingScenario.CreateAsync(database);
        var own = await school.AddSectionAsync(school.Section(room: "V.A205"));
        await school.AddSectionAsync(school.Section(course: school.OtherCourse));

        var section = Assert.Single((await school.ReadPlanAsync(school.Head)).GetProperty("sections").EnumerateArray());
        Assert.Equal(own, section.GetProperty("id").GetGuid());
        Assert.Equal("V.A205", section.GetProperty("sessions")[0].GetProperty("room").GetString());
    }

    [Fact]
    public async Task New_values_in_a_draft_keep_the_section_and_its_lecturer()
    {
        var school = await TeachingScenario.CreateAsync(database);
        var sent = school.Section(weekday: 1);
        var (section, lecturer) = (await school.AddSectionAsync(sent), await school.AddLecturerAsync());
        await school.AssignAsync(school.Head, section, lecturer);

        await school.SendAsync(sent with { StudentCount = 70, Sessions = [new(4, 6, 8, "B202")] });
        await school.UpdatePlansAsync();
        await school.UpdatePlansAsync();

        var updated = await school.ReadSectionAsync(school.Head, section);
        Assert.Equal(lecturer, updated.GetProperty("lecturer").GetProperty("id").GetGuid());
        Assert.Equal(70, updated.GetProperty("studentCount").GetInt32());
        Assert.Equal("B202", Assert.Single(updated.GetProperty("sessions").EnumerateArray()).GetProperty("room").GetString());
        Assert.Equal(["course_section.received", "course_section.assigned", "course_section.received"],
            (await database.ReadHistoryAsync(section)).Select(row => row.Action));
        Assert.Empty((await school.ReadPlanAsync(school.Head)).GetProperty("schoolChanges").EnumerateArray());
    }

    [Fact]
    public async Task A_new_timetable_that_clashes_keeps_the_lecturer_and_blocks_submitting()
    {
        var school = await TeachingScenario.CreateAsync(database);
        var moved = school.Section(weekday: 2);
        var (first, second, lecturer) = (await school.AddSectionAsync(school.Section(weekday: 1)), await school.AddSectionAsync(moved),
            await school.AddLecturerAsync());
        await school.AssignAsync(school.Head, first, lecturer);
        await school.AssignAsync(school.Head, second, lecturer);

        await school.SendAsync(moved with { Sessions = [new(1, 3, 5, "A1")] });
        await school.UpdatePlansAsync();

        var plan = await school.ReadPlanAsync(school.Head);
        foreach (var section in plan.GetProperty("sections").EnumerateArray())
        {
            Assert.Equal(lecturer, section.GetProperty("lecturer").GetProperty("id").GetGuid());
            Assert.Equal(JsonValueKind.Object, section.GetProperty("lecturer").GetProperty("clash").ValueKind);
        }
        Assert.Equal(2, plan.GetProperty("totals").GetProperty("warnings").GetInt32());
        var (status, detail) = await school.MoveAsync(school.Head, "submit");
        Assert.Equal(HttpStatusCode.Conflict, status);
        Assert.StartsWith("Giảng viên đang trùng lịch ở 2 lớp", detail);

        await school.AssignAsync(school.Head, second, await school.AddLecturerAsync());
        Assert.Equal((HttpStatusCode.NoContent, null), await school.MoveAsync(school.Head, "submit"));
    }

    [Fact]
    public async Task A_removed_section_goes_away_only_after_its_lecturer_was_taken_off()
    {
        var school = await TeachingScenario.CreateAsync(database);
        var (kept, empty) = (school.Section(), school.Section());
        var (section, unassigned) = (await school.AddSectionAsync(kept), await school.AddSectionAsync(empty));
        await school.AssignAsync(school.Head, section, await school.AddLecturerAsync());

        await school.WithdrawAsync(kept.ClassCode);
        await school.WithdrawAsync(empty.ClassCode);
        await school.UpdatePlansAsync();

        var plan = await school.ReadPlanAsync(school.Head);
        Assert.Equal(section, Assert.Single(plan.GetProperty("sections").EnumerateArray()).GetProperty("id").GetGuid());
        Assert.Equal((kept.ClassCode, "REMOVED"), ReadChange(plan));
        Assert.Equal("course_section.removed", (await database.ReadHistoryAsync(unassigned))[^1].Action);
        Assert.Equal((HttpStatusCode.Conflict, $"Phòng Đào tạo đã bỏ 1 lớp còn giảng viên: {kept.ClassCode}. Hãy bỏ giảng viên khỏi các lớp này."),
            await school.MoveAsync(school.Head, "submit"));
        Assert.Equal((HttpStatusCode.Conflict, "Phòng Đào tạo đã bỏ lớp này. Hãy bỏ giảng viên khỏi lớp."),
            await school.AssignAsync(school.Head, section, await school.AddLecturerAsync()));

        Assert.Equal((HttpStatusCode.NoContent, null), await school.AssignAsync(school.Head, section, null));
        Assert.Empty((await school.ReadPlanAsync(school.Head)).GetProperty("sections").EnumerateArray());
        Assert.Equal("course_section.removed", (await database.ReadHistoryAsync(section))[^1].Action);
    }

    [Fact]
    public async Task A_submitted_plan_stays_and_cannot_be_approved_until_the_department_saw_the_change()
    {
        var school = await TeachingScenario.CreateAsync(database);
        var sent = school.Section(weekday: 1);
        var section = await school.AddSectionAsync(sent);
        await school.AssignAsync(school.Head, section, await school.AddLecturerAsync());
        await school.MoveAsync(school.Head, "submit");

        await school.SendAsync(sent with { Sessions = [new(5, 1, 3, "A101")] });
        await school.UpdatePlansAsync();

        var plan = await school.ReadPlanAsync(school.Dean);
        Assert.Equal(1, ReadWeekday(plan));
        Assert.Equal((sent.ClassCode, "CHANGED"), ReadChange(plan));
        Assert.Equal(5, plan.GetProperty("schoolChanges")[0].GetProperty("sessions")[0].GetProperty("weekday").GetInt32());
        Assert.Equal(1, plan.GetProperty("totals").GetProperty("schoolChanges").GetInt32());
        var (status, detail) = await school.MoveAsync(school.Dean, "approve");
        Assert.Equal(HttpStatusCode.Conflict, status);
        Assert.Contains($"Phòng Đào tạo đã đổi dữ liệu của 1 lớp sau khi gửi: {sent.ClassCode}.", detail);

        Assert.Equal((HttpStatusCode.NoContent, null), await school.MoveAsync(school.Dean, "reject", "Lịch đã đổi."));
        var rejected = await school.ReadPlanAsync(school.Head);
        Assert.Equal(5, ReadWeekday(rejected));
        Assert.Equal(JsonValueKind.Object, rejected.GetProperty("sections")[0].GetProperty("lecturer").ValueKind);
        await school.MoveAsync(school.Head, "submit");
        Assert.Equal((HttpStatusCode.NoContent, null), await school.MoveAsync(school.Dean, "approve"));
    }

    [Fact]
    public async Task An_approved_plan_stays_until_the_dean_reopens_it()
    {
        var school = await TeachingScenario.CreateAsync(database);
        var (changed, removed) = (school.Section(weekday: 1), school.Section(weekday: 2));
        foreach (var sent in new[] { changed, removed })
            await school.AssignAsync(school.Head, await school.AddSectionAsync(sent), await school.AddLecturerAsync());
        await school.MoveAsync(school.Head, "submit");
        Assert.Equal((HttpStatusCode.NoContent, null), await school.MoveAsync(school.Dean, "approve"));

        await school.SendAsync(changed with { Sessions = [new(6, 1, 3, "A101")] });
        await school.WithdrawAsync(removed.ClassCode);
        await school.UpdatePlansAsync();

        var approved = await school.ReadPlanAsync(school.Dean);
        Assert.Equal("DEAN_APPROVED", approved.GetProperty("plan").GetProperty("status").GetString());
        Assert.Equal([1, 2], ReadWeekdays(approved));
        Assert.Equal(2, approved.GetProperty("schoolChanges").GetArrayLength());

        Assert.Equal((HttpStatusCode.NoContent, null), await school.MoveAsync(school.Dean, "reopen", "Lịch đã đổi."));
        var reopened = await school.ReadPlanAsync(school.Head);
        Assert.Equal([2, 6], ReadWeekdays(reopened));
        Assert.Equal((removed.ClassCode, "REMOVED"), ReadChange(reopened));
        Assert.All(reopened.GetProperty("sections").EnumerateArray(),
            section => Assert.Equal(JsonValueKind.Object, section.GetProperty("lecturer").ValueKind));
    }

    private static (string?, string?) ReadChange(JsonElement plan)
    {
        var change = Assert.Single(plan.GetProperty("schoolChanges").EnumerateArray());
        return (change.GetProperty("classCode").GetString(), change.GetProperty("kind").GetString());
    }

    private static int ReadWeekday(JsonElement plan) => Assert.Single(ReadWeekdays(plan));

    private static int[] ReadWeekdays(JsonElement plan) => [.. plan.GetProperty("sections").EnumerateArray()
        .Select(section => section.GetProperty("sessions")[0].GetProperty("weekday").GetInt32()).Order()];
}
