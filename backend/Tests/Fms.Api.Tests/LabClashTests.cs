using System.Net;
using Fms.Shared.Infrastructure;
using static Fms.Api.Tests.LabScenario;

namespace Fms.Api.Tests;

public sealed class LabClashTests(DatabaseFixture database)
{
    [Fact]
    public async Task The_weekly_room_is_freed_when_a_class_moves_and_its_new_room_is_taken()
    {
        using var office = await EOfficeScenario.CreateAsync(database);
        using var lab = await CreateAsync(database, office: office);
        var oldDay = lab.Today.AddDays(2);
        var newDay = oldDay.AddDays(1);
        var original = lab.Code.Replace("A101", "a 101");
        var (semester, code) = await AddClassAsync(office, oldDay, original);
        var newCode = "New-" + lab.Code;
        var destination = await lab.NewRoomAsync(newCode);

        Refused(await SendAsync(lab.Author, HttpMethod.Post, Bookings, lab.Draft(oldDay)), HttpStatusCode.Conflict,
            $"Phòng {original} đã có lớp Học phần ({code}) ({oldDay:dd/MM/yyyy}, tiết 4–6).");
        var teaching = await SendAsync(lab.Author, HttpMethod.Post, Bookings, lab.Draft(oldDay, room: destination));
        Assert.Equal(["Người đặt có lịch dạy vào giờ này."], teaching.Body.GetProperty("warnings").EnumerateArray().Select(text => text.GetString()));
        Refused(await SendAsync(lab.Author, HttpMethod.Put, $"{Bookings}/{Id(teaching)}",
            lab.Draft(oldDay, version: await VersionAsync(lab.Author, $"{Bookings}/{Id(teaching)}"))), HttpStatusCode.Conflict,
            $"Phòng {original} đã có lớp Học phần ({code}) ({oldDay:dd/MM/yyyy}, tiết 4–6).");
        var id = await SubmitMoveAsync(office, semester, code, oldDay, newDay, newCode);
        var waiting = await SendAsync(lab.Author, HttpMethod.Post, Bookings, lab.Draft(newDay, room: destination));
        var booking = Id(waiting);
        Assert.Contains("đơn đổi lịch đang chờ duyệt", waiting.Body.GetProperty("warnings")[0].GetString());
        Assert.Equal(Done, (await office.MoveAsync(office.Dean, id, "approve")).Status);
        Assert.Equal(HttpStatusCode.Conflict, await lab.DecideAsync(booking));
        var afterMove = await GetAsync(lab.Author, $"{Bookings}/{booking}");
        Assert.Contains($"Học phần ({code})", afterMove.GetProperty("warnings")[0].GetString());
        await lab.BookAsync(draft: lab.Draft(oldDay));
        Refused(await SendAsync(lab.Author, HttpMethod.Post, Bookings, lab.Draft(newDay, room: destination)), HttpStatusCode.Conflict,
            $"Phòng {newCode} đã có lớp Học phần ({code}) ({newDay:dd/MM/yyyy}, tiết 4–6).");
        var schedule = await GetAsync(lab.Author, $"{Rooms}/{destination}/schedule?from={newDay:yyyy-MM-dd}");
        Assert.Contains(schedule.GetProperty("entries").EnumerateArray(), entry =>
            entry.GetProperty("kind").GetString() == "CLASS" && entry.GetProperty("title").GetString() == $"Học phần ({code})");
    }

    [Fact]
    public async Task Two_overlapping_bookings_and_two_decisions_on_one_booking_are_serialized()
    {
        using var lab = await CreateAsync(database);
        var first = await lab.BookAsync();
        var response = await SendAsync(lab.Author, HttpMethod.Post, Bookings, lab.Draft(purpose: "Nội dung riêng"));
        var second = Id(response);
        Assert.Equal(2, response.Body.GetProperty("warnings").GetArrayLength());
        Assert.DoesNotContain("Nội dung riêng", response.Body.GetProperty("warnings").ToString(), StringComparison.Ordinal);
        var firstVersion = await VersionAsync(lab.Author, $"{Bookings}/{first}");
        var approvals = await Task.WhenAll(lab.DecideAsync(first, version: firstVersion), lab.DecideAsync(first, actor: lab.Vice, version: firstVersion));
        Assert.Equal(new[] { Done, HttpStatusCode.Conflict }, approvals.Order());
        Assert.Equal(HttpStatusCode.Conflict, await lab.DecideAsync(second));

        var day = lab.Today.AddDays(2);
        var overlaps = new[] { await lab.BookAsync(draft: lab.Draft(day)), await lab.BookAsync(draft: lab.Draft(day, first: 6, last: 7)) };
        approvals = await Task.WhenAll(overlaps.Select(id => lab.DecideAsync(id)));
        Assert.Equal(new[] { Done, HttpStatusCode.Conflict }, approvals.Order());
        var third = await SendAsync(lab.Author, HttpMethod.Post, Bookings, lab.Draft(day, first: 6, last: 6));
        Assert.Equal(HttpStatusCode.Conflict, third.Status);
        Assert.Contains("đã có lịch đặt được duyệt", third.Body.GetProperty("detail").GetString());

        var (_, colleague) = await lab.PersonAsync("Lecturer", membership: lab.Department);
        var schedule = await GetAsync(colleague, $"{Rooms}/{lab.Room}/schedule?from={day:yyyy-MM-dd}");
        var slot = Assert.Single(schedule.GetProperty("entries").EnumerateArray(), entry => entry.GetProperty("kind").GetString() == "BOOKING");
        Assert.Equal(System.Text.Json.JsonValueKind.Null, slot.GetProperty("title").ValueKind);
        schedule = await GetAsync(lab.Secretary, $"{Rooms}/{lab.Room}/schedule?from={day:yyyy-MM-dd}");
        Assert.Contains(schedule.GetProperty("entries").EnumerateArray(), entry => entry.GetProperty("title").GetString() == "Thực hành môn học");
        Assert.All(schedule.GetProperty("entries").EnumerateArray().Where(entry => entry.GetProperty("kind").GetString() == "WAITING"),
            entry => Assert.Equal(System.Text.Json.JsonValueKind.Null, entry.GetProperty("title").ValueKind));
        Assert.Contains(schedule.GetProperty("entries").EnumerateArray(), entry => entry.GetProperty("kind").GetString() == "WAITING");
        schedule = await GetAsync(lab.Secretary, $"{Rooms}/{lab.Room}/schedule");
        var monday = lab.Today.AddDays(1 - VietnamDate.Weekday(lab.Today));
        Assert.Equal(($"{monday:yyyy-MM-dd}", $"{monday.AddDays(6):yyyy-MM-dd}"),
            (schedule.GetProperty("from").GetString(), schedule.GetProperty("to").GetString()));
    }

    [Fact]
    public async Task A_waiting_booking_warns_an_EOffice_request_and_an_approved_booking_refuses_it()
    {
        using var office = await EOfficeScenario.CreateAsync(database);
        using var lab = await CreateAsync(database, office: office);
        var oldDay = lab.Today.AddDays(2);
        var newDay = oldDay.AddDays(1);
        var (semester, code) = await AddClassAsync(office, oldDay, "Old-" + lab.Code, "20942");
        var booking = await lab.BookAsync(draft: lab.Draft(newDay, purpose: "Lịch riêng của người đặt"));
        var id = await SubmitMoveAsync(office, semester, code, oldDay, newDay, lab.Code);
        var detail = await office.ReadAsync(id);
        var warnings = detail.GetProperty("classCheck").GetProperty("waiting");
        Assert.Equal(2, warnings.GetArrayLength());
        Assert.DoesNotContain("Lịch riêng", warnings.ToString(), StringComparison.Ordinal);
        Assert.Equal(Done, await lab.DecideAsync(booking));
        var decision = await office.MoveAsync(office.Dean, id, "approve");
        Assert.Equal(HttpStatusCode.Conflict, decision.Status);
        Assert.Equal($"Phòng {lab.Code} đã có lịch đặt phòng Lab ({newDay:dd/MM/yyyy}, tiết 4–6).", decision.Detail);
    }

    [Fact]
    public async Task A_class_change_and_booking_cannot_take_the_same_room_in_parallel()
    {
        using var office = await EOfficeScenario.CreateAsync(database);
        using var lab = await CreateAsync(database, office: office);
        var oldDay = lab.Today.AddDays(2);
        var newDay = oldDay.AddDays(1);
        var (semester, code) = await AddClassAsync(office, oldDay, "Old-" + lab.Code, "20943");
        var booking = await lab.BookAsync(draft: lab.Draft(newDay));
        var request = await SubmitMoveAsync(office, semester, code, oldDay, newDay, lab.Code);

        var classDecision = office.MoveAsync(office.Dean, request, "approve");
        var bookingDecision = lab.DecideAsync(booking);
        var decisions = new[] { (await classDecision).Status, await bookingDecision };
        Assert.Equal(new[] { Done, HttpStatusCode.Conflict }, decisions.Order());

        var version = await VersionAsync(lab.Admin, $"{Rooms}/{lab.Room}");
        var later = await lab.BookAsync(draft: lab.Draft(newDay.AddDays(1)));
        var stop = lab.StopAsync(version);
        var approve = lab.DecideAsync(later);
        Assert.Equal(HttpStatusCode.Conflict, (await stop).Status);
        Assert.Equal(Done, await approve);
    }

    [Fact]
    public async Task A_room_is_never_stopped_and_booked_at_the_same_time()
    {
        using var lab = await CreateAsync(database);
        var version = await VersionAsync(lab.Admin, $"{Rooms}/{lab.Room}");
        var stop = lab.StopAsync(version);
        var book = SendAsync(lab.Author, HttpMethod.Post, Bookings, lab.Draft());
        var (stopped, booked) = ((await stop).Status, (await book).Status);
        Assert.Contains((stopped, booked), new[] { (Done, HttpStatusCode.Conflict), (HttpStatusCode.Conflict, HttpStatusCode.OK) });
    }

    private async Task<(Guid Semester, string Code)> AddClassAsync(EOfficeScenario office, DateOnly day, string room, string term = "20941")
    {
        var code = office.Class("LAB");
        await using var command = database.Source.CreateCommand("""
            WITH semester AS (
                INSERT INTO semesters (code,academic_year,starts_on,ends_on)
                VALUES (@term,2094,@day-7,@day+7) RETURNING id
            ), plan AS (
                INSERT INTO teaching_plans (department_id,semester_id,status,reviewed_by,reviewed_at)
                SELECT @department,id,'DEAN_APPROVED',@dean,now() FROM semester RETURNING id
            ), course AS (
                INSERT INTO courses (department_id,code,name,credits) VALUES (@department,@course,'Học phần',3) RETURNING id
            ), section AS (
                INSERT INTO course_sections (plan_id,course_id,class_code,student_count)
                SELECT plan.id,course.id,@class,30 FROM plan CROSS JOIN course RETURNING id
            ), session AS (
                INSERT INTO section_sessions (section_id,weekday,first_period,last_period,room)
                SELECT id,@weekday,4,6,@room FROM section
            ), assignment AS (
                INSERT INTO teaching_assignments (section_id,lecturer_id) SELECT id,@author FROM section
            )
            SELECT id FROM semester
            """);
        command.Parameters.AddWithValue("term", term);
        command.Parameters.AddWithValue("day", day);
        command.Parameters.AddWithValue("department", office.Department);
        command.Parameters.AddWithValue("dean", office.DeanId);
        command.Parameters.AddWithValue("author", office.AuthorId);
        command.Parameters.AddWithValue("course", Guid.NewGuid().ToString("N"));
        command.Parameters.AddWithValue("class", code);
        command.Parameters.AddWithValue("weekday", (short)VietnamDate.Weekday(day));
        command.Parameters.AddWithValue("room", room);
        return ((Guid)(await command.ExecuteScalarAsync(Cancel))!, code);
    }

    private static async Task<Guid> SubmitMoveAsync(EOfficeScenario office, Guid semester, string code, DateOnly oldDay, DateOnly newDay, string room)
    {
        var form = EOfficeScenario.Form("CLASS_CHANGE", submit: true);
        form["semesterId"] = semester.ToString();
        form["classCode"] = code;
        form["oldDate"] = EOfficeScenario.Date(oldDay);
        form["oldFirstPeriod"] = "4";
        form["newDate"] = EOfficeScenario.Date(newDay);
        form["newFirstPeriod"] = "4";
        form["newLastPeriod"] = "6";
        form["newRoom"] = room;
        var request = await office.CreateRequestAsync(form);
        Assert.Equal(Done, (await office.MoveAsync(office.Head, request, "approve")).Status);
        return request;
    }
}
