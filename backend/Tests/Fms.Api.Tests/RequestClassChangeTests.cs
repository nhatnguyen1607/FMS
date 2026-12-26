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
        var form = Move(scenario, semester, scenario.Class("A"), "2026-08-17", 1, "2026-08-18", 4, 6);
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
        form["newRoom"] = scenario.Room("A101");
        form["newFirstPeriod"] = "1";
        form["newLastPeriod"] = "3";
        await RefusedAsync(scenario, form, "Lịch mới phải khác lịch cũ.");
        form["newRoom"] = scenario.Room("A101").ToLowerInvariant().Replace("a1", "a 1");
        await RefusedAsync(scenario, form, "Lịch mới phải khác lịch cũ.");
        form["newFirstPeriod"] = "21";
        await RefusedAsync(scenario, form, "Tiết học mới phải từ 1 đến 20 và theo đúng thứ tự.");
        form["newFirstPeriod"] = "1";
        form["newRoom"] = "";
        await RefusedAsync(scenario, form, "Phòng học mới cần từ 1 đến 50 ký tự.");

        form = Move(scenario, semester, scenario.Class("A"), "2026-08-17", 1, "2026-08-18", 4, 6);
        await RefusedAsync(scenario, form, await BusyAsync(scenario.AuthorId, scenario.Class("B"), scenario.Room("A101"), "18/08/2026, tiết 4–6"), HttpStatusCode.Conflict);
        var first = await scenario.CreateRequestAsync(Move(scenario, semester, scenario.Class("B"), "2026-08-18", 4, "2026-08-19", 7, 9));
        var detail = await scenario.ReadAsync(first);
        Assert.Equal(6, detail.GetProperty("classChange").GetProperty("oldLastPeriod").GetInt32());
        Assert.Equal(Done, (await scenario.MoveAsync(scenario.Author, first, "submit")).Status);
        var secretaryOptions = await GetAsync(scenario.Secretary, $"{Requests}/class-options?semesterId={semester}&requestId={first}");
        Assert.Equal(2, secretaryOptions.GetProperty("classes").GetArrayLength());
        await RefusedAsync(scenario, form, await BusyAsync(scenario.AuthorId, scenario.Class("B"), scenario.Room("A101"), "18/08/2026, tiết 4–6"), HttpStatusCode.Conflict);
        Assert.Equal(Done, (await scenario.MoveAsync(scenario.Head, first, "approve")).Status);
        Assert.Equal(Done, (await scenario.MoveAsync(scenario.Dean, first, "approve")).Status);
        var second = await scenario.CreateRequestAsync(form);
        Assert.Equal(Done, (await scenario.MoveAsync(scenario.Author, second, "submit")).Status);
        await RefusedAsync(scenario, form, "Buổi học này đã có đơn đổi lịch khác.", HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task Two_overlapping_moves_can_wait_but_approvals_at_once_cannot_both_pass()
    {
        using var scenario = await CreateAsync(database);
        var (semester, plan) = await AddPlanAsync(scenario);
        await AddClassAsync(scenario, plan, scenario.Class("A"), 1, 1, 3);
        await AddClassAsync(scenario, plan, scenario.Class("B"), 2, 4, 6);
        Guid[] requests =
        [
            await SubmitAsync(scenario, Move(scenario, semester, scenario.Class("A"), "2026-08-17", 1, "2026-08-19", 8, 9)),
            await SubmitAsync(scenario, Move(scenario, semester, scenario.Class("B"), "2026-08-18", 4, "2026-08-19", 8, 9)),
        ];
        foreach (var id in requests) Assert.Equal(Done, (await scenario.MoveAsync(scenario.Head, id, "approve")).Status);
        var results = await Task.WhenAll(requests.Select(id => scenario.MoveAsync(scenario.Dean, id, "approve")));
        Assert.Equal(new[] { Done, HttpStatusCode.Conflict }, results.Select(result => result.Status).Order());
    }

    [Fact]
    public async Task Two_lecturers_of_one_class_cannot_both_move_the_same_session()
    {
        using var scenario = await CreateAsync(database);
        var (semester, plan) = await AddPlanAsync(scenario);
        await AddClassAsync(scenario, plan, scenario.Class("A"), 1, 1, 3);
        var colleague = await AddColleagueAsync(scenario, plan);

        var form = Move(scenario, semester, scenario.Class("A"), "2026-08-17", 1, "2026-08-19", 8, 10);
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
        var moved = Move(scenario, semester, scenario.Class("B"), "2026-08-18", 4, "2026-08-19", 7, 9);
        moved["submit"] = "true";
        var id = await scenario.CreateRequestAsync(moved, colleague);
        var form = Move(scenario, semester, scenario.Class("A"), "2026-08-17", 1, "2026-08-18", 4, 6);
        await RefusedAsync(scenario, form, await BusyAsync(scenario.AuthorId, scenario.Class("B"), scenario.Room("A101"), "18/08/2026, tiết 4–6"), HttpStatusCode.Conflict);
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
        var moved = Move(scenario, semester, scenario.Class("B"), "2026-08-18", 4, "2026-08-19", 7, 9);
        moved["submit"] = "true";
        var id = await scenario.CreateRequestAsync(moved, colleague);
        foreach (var approver in new[] { scenario.Head, scenario.Dean })
            Assert.Equal(Done, (await scenario.MoveAsync(approver, id, "approve", version: await scenario.VersionAsync(id, colleague))).Status);
        var form = Move(scenario, semester, scenario.Class("A"), "2026-08-17", 1, "2026-08-19", 9, 11);
        form["newRoom"] = scenario.Room("C103");
        await RefusedAsync(scenario, form,
            await BusyAsync(scenario.AuthorId, scenario.Class("B"), scenario.Room("B102"), "19/08/2026, tiết 7–9"), HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task A_class_cannot_move_onto_a_time_when_another_lecturer_of_it_teaches()
    {
        using var scenario = await CreateAsync(database);
        var (semester, plan) = await AddPlanAsync(scenario);
        await AddClassAsync(scenario, plan, scenario.Class("A"), 1, 1, 3);
        var (colleagueId, colleague) = await AddColleagueWithIdAsync(scenario, plan);
        await AddClassAsync(scenario, plan, scenario.Class("B"), 3, 7, 9, colleagueId);
        var form = Move(scenario, semester, scenario.Class("A"), "2026-08-17", 1, "2026-08-19", 9, 11);
        await RefusedAsync(scenario, form,
            await BusyAsync(colleagueId, scenario.Class("B"), scenario.Room("A101"), "19/08/2026, tiết 7–9"), HttpStatusCode.Conflict);

        var away = Move(scenario, semester, scenario.Class("B"), "2026-08-19", 7, "2026-08-20", 1, 3);
        away["submit"] = "true";
        var id = await scenario.CreateRequestAsync(away, colleague);
        foreach (var approver in new[] { scenario.Head, scenario.Dean })
            Assert.Equal(Done, (await scenario.MoveAsync(approver, id, "approve", version: await scenario.VersionAsync(id, colleague))).Status);
        await scenario.CreateRequestAsync(form);
        form["newDate"] = "2026-08-20";
        form["newRoom"] = scenario.Room("C103");
        form["newFirstPeriod"] = "3";
        form["newLastPeriod"] = "5";
        await RefusedAsync(scenario, form,
            await BusyAsync(colleagueId, scenario.Class("B"), scenario.Room("B102"), "20/08/2026, tiết 1–3"), HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task A_waiting_request_of_another_lecturer_warns_without_telling_whose_it_is()
    {
        using var scenario = await CreateAsync(database);
        var (semester, plan) = await AddPlanAsync(scenario);
        await AddClassAsync(scenario, plan, scenario.Class("A"), 1, 1, 3);
        var (colleagueId, colleague) = await AddColleagueWithIdAsync(scenario, plan);
        await AddClassAsync(scenario, plan, scenario.Class("B"), 2, 4, 6, colleagueId);
        var waiting = Move(scenario, semester, scenario.Class("B"), "2026-08-18", 4, "2026-08-19", 7, 9);
        await scenario.CreateRequestAsync(waiting, colleague);
        var id = await scenario.CreateRequestAsync(Move(scenario, semester, scenario.Class("A"), "2026-08-17", 1, "2026-08-19", 9, 11));
        Assert.Empty(await WarningsAsync(scenario, id));

        await SubmitAsync(scenario, waiting, colleague);
        var name = await database.ReadAsync<string>("SELECT full_name FROM users WHERE id=@id", colleagueId);
        Assert.Equal(
            [
                $"Giảng viên {name} có thể bận: một đơn đổi lịch khác đang chờ duyệt vào giờ này.",
                $"Phòng {scenario.Room("B102")} cũng được xin trong một đơn khác đang chờ duyệt vào giờ này.",
            ], await WarningsAsync(scenario, id));
        Assert.Equal(Done, (await scenario.MoveAsync(scenario.Author, id, "submit")).Status);
        Assert.Equal(2, (await WarningsAsync(scenario, id, scenario.Head)).Length);
    }

    [Fact]
    public async Task A_room_that_another_faculty_uses_is_taken()
    {
        using var scenario = await CreateAsync(database);
        var (semester, plan) = await AddPlanAsync(scenario);
        await AddClassAsync(scenario, plan, scenario.Class("A"), 1, 1, 3);
        await ReceiveClassAsync(scenario, scenario.Class("X"), 3, 7, 9, scenario.Room("B102"));
        var form = Move(scenario, semester, scenario.Class("A"), "2026-08-17", 1, "2026-08-19", 9, 11);
        form["newRoom"] = scenario.Room("b 102");
        await RefusedAsync(scenario, form,
            $"Phòng {scenario.Room("B102")} đã có lớp Học phần ({scenario.Class("X")}) (19/08/2026, tiết 7–9).", HttpStatusCode.Conflict);
        form["newFirstPeriod"] = "10";
        await scenario.CreateRequestAsync(form);
    }

    [Fact]
    public async Task A_class_cannot_have_two_sessions_at_once()
    {
        using var scenario = await CreateAsync(database);
        var (semester, plan) = await AddPlanAsync(scenario);
        var code = scenario.Class("A");
        await AddClassAsync(scenario, plan, code, 1, 1, 3);
        await database.ReadAsync<int>("""
            INSERT INTO section_sessions (section_id,weekday,first_period,last_period,room)
            SELECT id,3,7,9,'Z1' FROM course_sections WHERE plan_id=@id RETURNING 1
            """, plan);
        await RefusedAsync(scenario, Move(scenario, semester, code, "2026-08-17", 1, "2026-08-19", 9, 11),
            $"Lớp Học phần ({code}) đã có buổi học tại phòng Z1 (19/08/2026, tiết 7–9).", HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task Every_approval_checks_again_what_changed_since_the_request_was_sent()
    {
        using var scenario = await CreateAsync(database);
        var (semester, plan) = await AddPlanAsync(scenario);
        await AddClassAsync(scenario, plan, scenario.Class("A"), 1, 1, 3);
        var id = await SubmitAsync(scenario, Move(scenario, semester, scenario.Class("A"), "2026-08-17", 1, "2026-08-19", 9, 11));
        Assert.Equal(Done, (await scenario.MoveAsync(scenario.Head, id, "approve")).Status);

        await ReceiveClassAsync(scenario, scenario.Class("X"), 3, 7, 9, scenario.Room("B102"));
        var clash = $"Phòng {scenario.Room("B102")} đã có lớp Học phần ({scenario.Class("X")}) (19/08/2026, tiết 7–9).";
        var check = (await scenario.ReadAsync(id, scenario.Dean)).GetProperty("classCheck");
        Assert.Equal(clash, Assert.Single(check.GetProperty("certain").EnumerateArray()).GetString());
        Assert.Equal((HttpStatusCode.Conflict, clash), await scenario.MoveAsync(scenario.Dean, id, "approve"));
        Assert.Equal(Done, (await scenario.MoveAsync(scenario.Dean, id, "reject", "Phòng đã có lớp")).Status);
    }

    [Fact]
    public async Task A_request_cannot_be_approved_after_the_office_moved_its_session()
    {
        using var scenario = await CreateAsync(database);
        var (semester, plan) = await AddPlanAsync(scenario);
        await AddClassAsync(scenario, plan, scenario.Class("A"), 1, 1, 3);
        var id = await SubmitAsync(scenario, Move(scenario, semester, scenario.Class("A"), "2026-08-17", 1, "2026-08-19", 9, 11));
        await ReceiveClassAsync(scenario, scenario.Class("A"), 2, 1, 3, scenario.Room("A101"));
        var (status, message) = await scenario.MoveAsync(scenario.Head, id, "approve");
        Assert.Equal(HttpStatusCode.Conflict, status);
        Assert.StartsWith("Thời khóa biểu của lớp đã đổi", message);
    }

    [Fact]
    public async Task Lecturers_of_two_faculties_cannot_both_move_the_same_session()
    {
        using var scenario = await CreateAsync(database);
        var (semester, plan) = await AddPlanAsync(scenario);
        await AddClassAsync(scenario, plan, scenario.Class("A"), 1, 1, 3);
        var visitor = await AddColleagueAsync(scenario, plan, database.OtherFaculty, database.OtherDepartment);
        var form = Move(scenario, semester, scenario.Class("A"), "2026-08-17", 1, "2026-08-19", 8, 10);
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
        var form = Move(scenario, semester, scenario.Class("A"), "2026-08-17", 1, "2026-08-17", 2, 4);
        await scenario.CreateRequestAsync(form);

        await using var reopen = database.Source.CreateCommand(
            "UPDATE teaching_plans SET status='DRAFT',reviewed_by=NULL,reviewed_at=NULL WHERE id=@plan");
        reopen.Parameters.AddWithValue("plan", plan);
        await reopen.ExecuteNonQueryAsync(Cancel);
        await RefusedAsync(scenario, form, "Hãy chọn một lớp bạn đang dạy.");
        var options = await GetAsync(scenario.Author, $"{Requests}/class-options?semesterId={semester}");
        Assert.Equal(0, options.GetProperty("classes").GetArrayLength());
    }

    [Fact]
    public async Task A_cancelled_move_gives_the_old_time_back_only_while_nobody_else_took_it()
    {
        using var scenario = await CreateAsync(database);
        var (semester, plan) = await AddPlanAsync(scenario);
        await AddClassAsync(scenario, plan, scenario.Class("A"), 1, 1, 3);
        await AddClassAsync(scenario, plan, scenario.Class("B"), 2, 4, 6);
        var first = await ApproveAsync(Move(scenario, semester, scenario.Class("A"), "2026-08-17", 1, "2026-08-19", 7, 9));
        Assert.Equal((HttpStatusCode.Conflict, "Thời gian trong đơn đã qua nên không hủy được nữa."),
            await scenario.MoveAsync(scenario.Author, first, "cancel", "Không cần đổi nữa"));
        var second = await ApproveAsync(Move(scenario, semester, scenario.Class("B"), "2026-08-18", 4, "2026-08-17", 1, 3));
        // The timetable of the tests lies in the past, so both moves go ten years ahead on the same weekdays.
        await using (var ahead = database.Source.CreateCommand(
            "UPDATE class_changes SET old_date=old_date+3654,new_date=new_date+3654 WHERE request_id=ANY(@ids)"))
        {
            ahead.Parameters.AddWithValue("ids", new[] { first, second });
            await ahead.ExecuteNonQueryAsync(Cancel);
        }

        Assert.Equal(Done, (await scenario.MoveAsync(scenario.Author, first, "cancel", "Không cần đổi nữa")).Status);
        var (status, message) = await scenario.MoveAsync(scenario.Dean, first, "cancel/approve");
        Assert.Equal(HttpStatusCode.Conflict, status);
        Assert.StartsWith("Buổi học chưa trở về lịch cũ được. Giảng viên", message, StringComparison.Ordinal);
        Assert.Equal(Done, (await scenario.MoveAsync(scenario.Author, second, "cancel", "Không cần đổi nữa")).Status);
        Assert.Equal(Done, (await scenario.MoveAsync(scenario.Dean, second, "cancel/approve")).Status);
        Assert.Equal(Done, (await scenario.MoveAsync(scenario.Dean, first, "cancel/approve")).Status);
        Assert.Equal("CANCELLED", (await scenario.ReadAsync(first)).GetProperty("status").GetString());

        async Task<Guid> ApproveAsync(Dictionary<string, string> form)
        {
            var id = await SubmitAsync(scenario, form);
            Assert.Equal(Done, (await scenario.MoveAsync(scenario.Head, id, "approve")).Status);
            Assert.Equal(Done, (await scenario.MoveAsync(scenario.Dean, id, "approve")).Status);
            return id;
        }
    }

    [Fact]
    public async Task A_leave_shows_the_classes_it_misses_at_their_moved_time_and_other_requests_for_these_days()
    {
        using var scenario = await CreateAsync(database);
        var (semester, plan) = await AddPlanAsync(scenario);
        await AddClassAsync(scenario, plan, scenario.Class("A"), 1, 1, 3);
        await AddClassAsync(scenario, plan, scenario.Class("B"), 2, 4, 6);
        var move = await SubmitAsync(scenario, Move(scenario, semester, scenario.Class("A"), "2026-08-17", 1, "2026-08-19", 7, 9));
        Assert.Equal(Done, (await scenario.MoveAsync(scenario.Head, move, "approve")).Status);
        Assert.Equal(Done, (await scenario.MoveAsync(scenario.Dean, move, "approve")).Status);

        const string week = $"{Requests}/absence?startsOn=2026-08-17&endsOn=2026-08-23";
        var absence = await GetAsync(scenario.Author, week);
        Assert.True(absence.GetProperty("startsInPast").GetBoolean());
        Assert.Empty(absence.GetProperty("others").EnumerateArray());
        Assert.Equal([$"{scenario.Class("B")} 2026-08-18 4", $"{scenario.Class("A")} 2026-08-19 7"], Classes(absence));

        var leave = Form();
        (leave["startsOn"], leave["endsOn"]) = ("2026-08-18", "2026-08-18");
        var id = await SubmitAsync(scenario, leave);
        Assert.Equal([$"{scenario.Class("B")} 2026-08-18 4"], Classes((await scenario.ReadAsync(id, scenario.Head)).GetProperty("absence")));
        Assert.Empty((await scenario.ReadAsync(id)).GetProperty("absence").GetProperty("others").EnumerateArray());
        Assert.Equal(id, Assert.Single((await GetAsync(scenario.Author, week)).GetProperty("others").EnumerateArray()).GetProperty("id").GetGuid());
        Assert.Empty(Classes(await GetAsync(scenario.Vice, week)));

        Assert.Equal(HttpStatusCode.Forbidden, await StatusAsync(scenario.Dean, week));
        Assert.Equal(HttpStatusCode.NotFound, await StatusAsync(scenario.Vice, $"{week}&requestId={id}"));
        Assert.Equal(HttpStatusCode.BadRequest, await StatusAsync(scenario.Author, $"{Requests}/absence?startsOn=2026-08-23&endsOn=2026-08-17"));

        static string[] Classes(System.Text.Json.JsonElement found) => [.. found.GetProperty("classes").EnumerateArray().Select(item =>
            $"{item.GetProperty("classCode").GetString()} {item.GetProperty("day").GetString()} {item.GetProperty("firstPeriod").GetInt32()}")];
    }

    private static async Task<Guid> SubmitAsync(EOfficeScenario scenario, Dictionary<string, string> form, HttpClient? browser = null)
    {
        form["submit"] = "true";
        return await scenario.CreateRequestAsync(form, browser);
    }

    private static async Task<string?[]> WarningsAsync(EOfficeScenario scenario, Guid id, HttpClient? browser = null) =>
        [.. (await scenario.ReadAsync(id, browser)).GetProperty("classCheck").GetProperty("waiting").EnumerateArray().Select(item => item.GetString())];

    private async Task<string> BusyAsync(Guid lecturer, string code, string room, string time)
    {
        var name = await database.ReadAsync<string>("SELECT full_name FROM users WHERE id=@id", lecturer);
        return $"Giảng viên {name} đã có lịch dạy lớp Học phần ({code}) tại phòng {room} ({time}).";
    }

    /// <summary>A class that only the training office knows, without a plan in FMS.</summary>
    private async Task ReceiveClassAsync(EOfficeScenario scenario, string code, int weekday, int first, int last, string room)
    {
        await using var command = database.Source.CreateCommand("""
            WITH course AS (
                INSERT INTO courses (department_id,code,name,credits) VALUES (@department,@course,'Học phần',3) RETURNING id
            )
            INSERT INTO received_sections (semester_id,course_id,class_code,student_count,language,class_type,sessions)
            SELECT s.id,course.id,@class,30,'VI','STANDARD',jsonb_build_array(jsonb_build_object(
                'weekday',@weekday,'firstPeriod',@first,'lastPeriod',@last,'room',@room))
            FROM semesters s CROSS JOIN course WHERE s.code='20261'
            """);
        command.Parameters.AddWithValue("department", scenario.OtherDepartment);
        command.Parameters.AddWithValue("course", Guid.NewGuid().ToString("N"));
        command.Parameters.AddWithValue("class", code);
        command.Parameters.AddWithValue("weekday", weekday);
        command.Parameters.AddWithValue("first", first);
        command.Parameters.AddWithValue("last", last);
        command.Parameters.AddWithValue("room", room);
        await command.ExecuteNonQueryAsync(Cancel);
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

    private static Dictionary<string, string> Move(EOfficeScenario scenario, Guid semester, string code, string oldDate, int first, string newDate, int start, int end)
    {
        var form = Form("CLASS_CHANGE");
        form["semesterId"] = semester.ToString();
        form["classCode"] = code;
        form["oldDate"] = oldDate;
        form["oldFirstPeriod"] = first.ToString(System.Globalization.CultureInfo.InvariantCulture);
        form["newDate"] = newDate;
        form["newFirstPeriod"] = start.ToString(System.Globalization.CultureInfo.InvariantCulture);
        form["newLastPeriod"] = end.ToString(System.Globalization.CultureInfo.InvariantCulture);
        form["newRoom"] = scenario.Room("B102");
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
        Guid? lecturer = null, string room = "A101")
    {
        await using var command = database.Source.CreateCommand("""
            WITH course AS (
                INSERT INTO courses (department_id,code,name,credits) VALUES (@department,@course,'Học phần',3) RETURNING id
            ), section AS (
                INSERT INTO course_sections (plan_id,course_id,class_code,student_count) SELECT @plan,id,@class,30 FROM course RETURNING id
            ), session AS (
                INSERT INTO section_sessions (section_id,weekday,first_period,last_period,room)
                SELECT id,@weekday,@first,@last,@room FROM section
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
        command.Parameters.AddWithValue("room", scenario.Room(room));
        command.Parameters.AddWithValue("author", lecturer ?? scenario.AuthorId);
        await command.ExecuteNonQueryAsync(Cancel);
    }
}
