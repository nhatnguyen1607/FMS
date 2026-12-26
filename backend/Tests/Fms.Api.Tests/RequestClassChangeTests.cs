using System.Net;
using static Fms.Api.Tests.EOfficeScenario;

namespace Fms.Api.Tests;

public sealed class RequestClassChangeTests(DatabaseFixture database)
{
    [Fact]
    public async Task Validation_order_and_a_moved_session_that_frees_its_slot()
    {
        using var scenario = await CreateAsync(database);
        var (semester, plan) = await AddPlanAsync(scenario);
        await AddClassAsync(scenario, plan, scenario.Class("A"), 1, 1, 3);
        await AddClassAsync(scenario, plan, scenario.Class("B"), 2, 4, 6);
        var form = Move(semester, scenario.Class("A"), "2026-08-17", 1, "2026-08-18", 4, 6);
        var options = await GetAsync(scenario.Author, $"{Requests}/class-options?semesterId={semester}");
        Assert.Equal(2, options.GetProperty("classes").GetArrayLength());
        Assert.Equal(HttpStatusCode.Forbidden, await StatusAsync(scenario.Secretary, $"{Requests}/class-options?semesterId={semester}"));

        form["classCode"] = "Unknown class";
        form["oldDate"] = "invalid";
        form["newDate"] = "2026-08-01";
        await RefusedAsync(scenario, form, "Hãy chọn một lớp bạn đang dạy.");
        form["classCode"] = scenario.Class("A");
        await RefusedAsync(scenario, form, "Ngày học cũ không khớp với thời khóa biểu của lớp.");
        form["oldDate"] = "2026-08-17";
        await RefusedAsync(scenario, form, "Ngày học mới phải nằm trong học kỳ.");
        form["newDate"] = "2026-08-17";
        form["newRoom"] = "A101";
        form["newFirstPeriod"] = "1";
        form["newLastPeriod"] = "3";
        await RefusedAsync(scenario, form, "Lịch mới phải khác lịch cũ.");
        form["newFirstPeriod"] = "21";
        await RefusedAsync(scenario, form, "Tiết học mới phải từ 1 đến 20 và theo đúng thứ tự.");
        form["newFirstPeriod"] = "1";
        form["newRoom"] = "";
        await RefusedAsync(scenario, form, "Phòng học mới cần từ 1 đến 50 ký tự.");

        form = Move(semester, scenario.Class("A"), "2026-08-17", 1, "2026-08-18", 4, 6);
        await RefusedAsync(scenario, form, $"Bạn đã có lịch dạy lớp {scenario.Class("B")} tại phòng A101 (18/08/2026, tiết 4–6).", HttpStatusCode.Conflict);
        var first = await scenario.CreateRequestAsync(Move(semester, scenario.Class("B"), "2026-08-18", 4, "2026-08-19", 7, 9));
        var detail = await scenario.ReadAsync(first);
        Assert.Equal(6, detail.GetProperty("classChange").GetProperty("oldLastPeriod").GetInt32());
        Assert.Equal(Done, (await scenario.MoveAsync(scenario.Author, first, "submit")).Status);
        var secretaryOptions = await GetAsync(scenario.Secretary, $"{Requests}/class-options?semesterId={semester}&requestId={first}");
        Assert.Equal(2, secretaryOptions.GetProperty("classes").GetArrayLength());
        await RefusedAsync(scenario, form, $"Bạn đã có lịch dạy lớp {scenario.Class("B")} tại phòng A101 (18/08/2026, tiết 4–6).", HttpStatusCode.Conflict);
        Assert.Equal(Done, (await scenario.MoveAsync(scenario.Head, first, "approve")).Status);
        Assert.Equal(Done, (await scenario.MoveAsync(scenario.Dean, first, "approve")).Status);
        var second = await scenario.CreateRequestAsync(form);
        Assert.Equal(Done, (await scenario.MoveAsync(scenario.Author, second, "submit")).Status);
        await RefusedAsync(scenario, form, "Buổi học này đã có đơn đổi lịch khác.", HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task Simultaneous_submissions_of_overlapping_moves_cannot_both_pass()
    {
        using var scenario = await CreateAsync(database);
        var (semester, plan) = await AddPlanAsync(scenario);
        await AddClassAsync(scenario, plan, scenario.Class("A"), 1, 1, 3);
        await AddClassAsync(scenario, plan, scenario.Class("B"), 2, 4, 6);
        var first = await scenario.CreateRequestAsync(Move(semester, scenario.Class("A"), "2026-08-17", 1, "2026-08-19", 8, 9));
        var second = await scenario.CreateRequestAsync(Move(semester, scenario.Class("B"), "2026-08-18", 4, "2026-08-19", 8, 9));
        var results = await Task.WhenAll(scenario.MoveAsync(scenario.Author, first, "submit"),
            scenario.MoveAsync(scenario.Author, second, "submit"));
        Assert.Equal(new[] { Done, HttpStatusCode.Conflict }, results.Select(result => result.Status).Order());
    }

    [Fact]
    public async Task Two_lecturers_of_one_class_cannot_both_move_the_same_session()
    {
        using var scenario = await CreateAsync(database);
        var (semester, plan) = await AddPlanAsync(scenario);
        await AddClassAsync(scenario, plan, scenario.Class("A"), 1, 1, 3);
        var colleague = await AddColleagueAsync(scenario, plan);

        var form = Move(semester, scenario.Class("A"), "2026-08-17", 1, "2026-08-19", 8, 10);
        form["submit"] = "true";
        await scenario.CreateRequestAsync(form);
        Assert.Equal((HttpStatusCode.Conflict, "Buổi học này đã có đơn đổi lịch khác."), await CreateFailsAsync(colleague, form));
    }

    [Fact]
    public async Task A_session_that_a_colleague_moved_away_is_free_for_the_other_lecturer()
    {
        using var scenario = await CreateAsync(database);
        var (semester, plan) = await AddPlanAsync(scenario);
        await AddClassAsync(scenario, plan, scenario.Class("B"), 2, 4, 6);
        var colleague = await AddColleagueAsync(scenario, plan);
        await AddClassAsync(scenario, plan, scenario.Class("A"), 1, 1, 3);
        var moved = Move(semester, scenario.Class("B"), "2026-08-18", 4, "2026-08-19", 7, 9);
        moved["submit"] = "true";
        var id = await scenario.CreateRequestAsync(moved, colleague);
        var form = Move(semester, scenario.Class("A"), "2026-08-17", 1, "2026-08-18", 4, 6);
        await RefusedAsync(scenario, form, $"Bạn đã có lịch dạy lớp {scenario.Class("B")} tại phòng A101 (18/08/2026, tiết 4–6).", HttpStatusCode.Conflict);
        Assert.Equal(Done, (await scenario.MoveAsync(scenario.Head, id, "approve", version: await scenario.VersionAsync(id, colleague))).Status);
        Assert.Equal(Done, (await scenario.MoveAsync(scenario.Dean, id, "approve", version: await scenario.VersionAsync(id, colleague))).Status);
        await scenario.CreateRequestAsync(form);
    }

    [Fact]
    public async Task A_session_that_a_colleague_moved_is_busy_at_its_new_time_for_the_other_lecturer()
    {
        using var scenario = await CreateAsync(database);
        var (semester, plan) = await AddPlanAsync(scenario);
        await AddClassAsync(scenario, plan, scenario.Class("B"), 2, 4, 6);
        var colleague = await AddColleagueAsync(scenario, plan);
        await AddClassAsync(scenario, plan, scenario.Class("A"), 1, 1, 3);
        var moved = Move(semester, scenario.Class("B"), "2026-08-18", 4, "2026-08-19", 7, 9);
        moved["submit"] = "true";
        var id = await scenario.CreateRequestAsync(moved, colleague);
        foreach (var approver in new[] { scenario.Head, scenario.Dean })
            Assert.Equal(Done, (await scenario.MoveAsync(approver, id, "approve", version: await scenario.VersionAsync(id, colleague))).Status);
        await RefusedAsync(scenario, Move(semester, scenario.Class("A"), "2026-08-17", 1, "2026-08-19", 9, 11),
            $"Bạn đã có lịch dạy lớp {scenario.Class("B")} tại phòng B102 (19/08/2026, tiết 7–9).", HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task A_class_cannot_move_onto_a_time_when_another_lecturer_of_it_teaches()
    {
        using var scenario = await CreateAsync(database);
        var (semester, plan) = await AddPlanAsync(scenario);
        await AddClassAsync(scenario, plan, scenario.Class("A"), 1, 1, 3);
        var (colleagueId, colleague) = await AddColleagueWithIdAsync(scenario, plan);
        await AddClassAsync(scenario, plan, scenario.Class("B"), 3, 7, 9, colleagueId);
        var name = await database.ReadAsync<string>("SELECT full_name FROM users WHERE id=@id", colleagueId);
        var form = Move(semester, scenario.Class("A"), "2026-08-17", 1, "2026-08-19", 9, 11);
        await RefusedAsync(scenario, form,
            $"{name} cùng dạy lớp này và đã có lịch dạy lớp {scenario.Class("B")} (19/08/2026, tiết 7–9).", HttpStatusCode.Conflict);

        var away = Move(semester, scenario.Class("B"), "2026-08-19", 7, "2026-08-20", 1, 3);
        away["submit"] = "true";
        var id = await scenario.CreateRequestAsync(away, colleague);
        foreach (var approver in new[] { scenario.Head, scenario.Dean })
            Assert.Equal(Done, (await scenario.MoveAsync(approver, id, "approve", version: await scenario.VersionAsync(id, colleague))).Status);
        await scenario.CreateRequestAsync(form);
        form["newDate"] = "2026-08-20";
        form["newFirstPeriod"] = "3";
        form["newLastPeriod"] = "5";
        await RefusedAsync(scenario, form,
            $"{name} cùng dạy lớp này và đã có lịch dạy lớp {scenario.Class("B")} (20/08/2026, tiết 1–3).", HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task A_waiting_request_of_another_lecturer_counts_without_showing_what_it_says()
    {
        using var scenario = await CreateAsync(database);
        var (semester, plan) = await AddPlanAsync(scenario);
        await AddClassAsync(scenario, plan, scenario.Class("A"), 1, 1, 3);
        await AddClassAsync(scenario, plan, scenario.Class("C"), 4, 1, 3);
        var (colleagueId, colleague) = await AddColleagueWithIdAsync(scenario, plan);
        await AddClassAsync(scenario, plan, scenario.Class("B"), 2, 4, 6, colleagueId);
        await AddClassAsync(scenario, plan, scenario.Class("D"), 5, 1, 3);
        var waiting = Move(semester, scenario.Class("B"), "2026-08-18", 4, "2026-08-19", 7, 9);
        await scenario.CreateRequestAsync(waiting, colleague);
        var form = Move(semester, scenario.Class("A"), "2026-08-17", 1, "2026-08-19", 9, 11);
        await scenario.CreateRequestAsync(form);

        waiting["submit"] = "true";
        await scenario.CreateRequestAsync(waiting, colleague);
        var name = await database.ReadAsync<string>("SELECT full_name FROM users WHERE id=@id", colleagueId);
        await RefusedAsync(scenario, form, $"{name} cùng dạy lớp này và không trống lịch vào giờ mới.", HttpStatusCode.Conflict);

        var shared = Move(semester, scenario.Class("C"), "2026-08-20", 1, "2026-08-21", 7, 9);
        shared["submit"] = "true";
        await scenario.CreateRequestAsync(shared, colleague);
        await RefusedAsync(scenario, Move(semester, scenario.Class("D"), "2026-08-21", 1, "2026-08-21", 8, 10),
            $"Lớp {scenario.Class("C")} bạn cùng dạy đang có đơn xin đổi sang giờ này.", HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task Two_lecturers_cannot_give_the_same_colleague_two_classes_at_once()
    {
        using var scenario = await CreateAsync(database);
        var (semester, plan) = await AddPlanAsync(scenario);
        await AddClassAsync(scenario, plan, scenario.Class("A"), 1, 1, 3);
        var (colleagueId, colleague) = await AddColleagueWithIdAsync(scenario, plan);
        await AddClassAsync(scenario, plan, scenario.Class("B"), 2, 4, 6, colleagueId);
        var first = Move(semester, scenario.Class("A"), "2026-08-17", 1, "2026-08-19", 7, 9);
        var second = Move(semester, scenario.Class("B"), "2026-08-18", 4, "2026-08-19", 8, 10);
        first["submit"] = second["submit"] = "true";
        var results = await Task.WhenAll(SendAsync(scenario.Author, HttpMethod.Post, Requests, first),
            SendAsync(colleague, HttpMethod.Post, Requests, second));
        Assert.Equal(new[] { HttpStatusCode.OK, HttpStatusCode.Conflict }, results.Select(result => result.Status).Order());
    }

    [Fact]
    public async Task Lecturers_of_two_faculties_cannot_both_move_the_same_session()
    {
        using var scenario = await CreateAsync(database);
        var (semester, plan) = await AddPlanAsync(scenario);
        await AddClassAsync(scenario, plan, scenario.Class("A"), 1, 1, 3);
        var visitor = await AddColleagueAsync(scenario, plan, database.OtherFaculty, database.OtherDepartment);
        var form = Move(semester, scenario.Class("A"), "2026-08-17", 1, "2026-08-19", 8, 10);
        form["submit"] = "true";
        await scenario.CreateRequestAsync(form);
        form["submit"] = "false";
        Assert.Equal((HttpStatusCode.Conflict, "Buổi học này đã có đơn đổi lịch khác."), await CreateFailsAsync(visitor, form));
    }

    [Fact]
    public async Task A_session_can_shift_within_its_day_and_only_approved_plans_count()
    {
        using var scenario = await CreateAsync(database);
        var (semester, plan) = await AddPlanAsync(scenario);
        await AddClassAsync(scenario, plan, scenario.Class("A"), 1, 1, 3);
        var form = Move(semester, scenario.Class("A"), "2026-08-17", 1, "2026-08-17", 2, 4);
        await scenario.CreateRequestAsync(form);

        await using var reopen = database.Source.CreateCommand(
            "UPDATE teaching_plans SET status='DRAFT',reviewed_by=NULL,reviewed_at=NULL WHERE id=@plan");
        reopen.Parameters.AddWithValue("plan", plan);
        await reopen.ExecuteNonQueryAsync(Cancel);
        await RefusedAsync(scenario, form, "Hãy chọn một lớp bạn đang dạy.");
        var options = await GetAsync(scenario.Author, $"{Requests}/class-options?semesterId={semester}");
        Assert.Equal(0, options.GetProperty("classes").GetArrayLength());
    }

    /// <summary>Another lecturer of every class that the plan has so far.</summary>
    private async Task<HttpClient> AddColleagueAsync(EOfficeScenario scenario, Guid plan, Guid? faculty = null, Guid? department = null) =>
        (await AddColleagueWithIdAsync(scenario, plan, faculty, department)).Browser;

    private async Task<(Guid Id, HttpClient Browser)> AddColleagueWithIdAsync(EOfficeScenario scenario, Guid plan, Guid? faculty = null,
        Guid? department = null)
    {
        var (id, colleague) = await scenario.AddPersonAsync("Lecturer", membership: department ?? scenario.Department, faculty: faculty);
        await using var share = database.Source.CreateCommand("""
            INSERT INTO teaching_assignments (section_id,lecturer_id,teaching_role)
            SELECT id,@colleague,'ASSIST' FROM course_sections WHERE plan_id=@plan
            """);
        share.Parameters.AddWithValue("colleague", id);
        share.Parameters.AddWithValue("plan", plan);
        await share.ExecuteNonQueryAsync(Cancel);
        return (id, colleague);
    }

    private static Dictionary<string, string> Move(Guid semester, string code, string oldDate, int first, string newDate, int start, int end)
    {
        var form = Form("CLASS_CHANGE");
        form["semesterId"] = semester.ToString();
        form["classCode"] = code;
        form["oldDate"] = oldDate;
        form["oldFirstPeriod"] = first.ToString(System.Globalization.CultureInfo.InvariantCulture);
        form["newDate"] = newDate;
        form["newFirstPeriod"] = start.ToString(System.Globalization.CultureInfo.InvariantCulture);
        form["newLastPeriod"] = end.ToString(System.Globalization.CultureInfo.InvariantCulture);
        form["newRoom"] = "B102";
        return form;
    }

    private static async Task RefusedAsync(EOfficeScenario scenario, Dictionary<string, string> form, string message,
        HttpStatusCode status = HttpStatusCode.BadRequest)
    {
        Assert.Equal((status, message), await CreateFailsAsync(scenario.Author, form));
    }

    private static async Task<(HttpStatusCode Status, string? Message)> CreateFailsAsync(HttpClient browser, Dictionary<string, string> form)
    {
        var (status, body) = await SendAsync(browser, HttpMethod.Post, Requests, form);
        return (status, body?.TryGetProperty("detail", out var detail) == true ? detail.GetString() : null);
    }

    private async Task<(Guid Semester, Guid Plan)> AddPlanAsync(EOfficeScenario scenario)
    {
        var semester = await database.ReadAsync<Guid>("SELECT id FROM semesters WHERE code='20261' AND @id IS NOT NULL", scenario.Faculty);
        await using var command = database.Source.CreateCommand("""
            INSERT INTO teaching_plans (department_id,semester_id,status,reviewed_by,reviewed_at)
            VALUES (@department,@semester,'DEAN_APPROVED',@dean,now()) RETURNING id
            """);
        command.Parameters.AddWithValue("department", scenario.Department);
        command.Parameters.AddWithValue("semester", semester);
        command.Parameters.AddWithValue("dean", scenario.DeanId);
        return (semester, (Guid)(await command.ExecuteScalarAsync(Cancel))!);
    }

    private async Task AddClassAsync(EOfficeScenario scenario, Guid plan, string code, short weekday, short first, short last,
        Guid? lecturer = null)
    {
        await using var command = database.Source.CreateCommand("""
            WITH course AS (
                INSERT INTO courses (department_id,code,name,credits) VALUES (@department,@course,'Học phần',3) RETURNING id
            ), section AS (
                INSERT INTO course_sections (plan_id,course_id,class_code,student_count) SELECT @plan,id,@class,30 FROM course RETURNING id
            ), session AS (
                INSERT INTO section_sessions (section_id,weekday,first_period,last_period,room)
                SELECT id,@weekday,@first,@last,'A101' FROM section
            )
            INSERT INTO teaching_assignments (section_id,lecturer_id) SELECT id,@author FROM section
            """);
        command.Parameters.AddWithValue("department", scenario.Department);
        command.Parameters.AddWithValue("course", Guid.NewGuid().ToString("N"));
        command.Parameters.AddWithValue("plan", plan);
        command.Parameters.AddWithValue("class", code);
        command.Parameters.AddWithValue("weekday", weekday);
        command.Parameters.AddWithValue("first", first);
        command.Parameters.AddWithValue("last", last);
        command.Parameters.AddWithValue("author", lecturer ?? scenario.AuthorId);
        await command.ExecuteNonQueryAsync(Cancel);
    }
}
