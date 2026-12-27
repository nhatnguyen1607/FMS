using System.Net;
using System.Text.Json;
using static Fms.Api.Tests.ThesisScenario;

namespace Fms.Api.Tests;

public sealed class ThesisProgressTests(DatabaseFixture database)
{
    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Outline_draft_and_fail_require_the_current_thesis_version()
    {
        var scenario = await CreateAsync(database);
        var thesis = await scenario.RegisterAsync();
        var stale = await scenario.ReadVersionAsync(thesis);
        Assert.Equal(Done, await scenario.ChooseReviewerAsync(thesis, scenario.ReviewerId));
        var path = $"{ThesesPath}/{thesis}";
        foreach (var version in new[] { null, stale })
        {
            Assert.Equal(HttpStatusCode.Conflict, (await WriteAsync(scenario.Supervisor, HttpMethod.Post,
                $"{path}/outline-approval", new { version })).Status);
            Assert.Equal(HttpStatusCode.Conflict, (await WriteAsync(scenario.Secretary, HttpMethod.Post,
                $"{path}/fail", new { reason = "Nghỉ học", version })).Status);
        }
        Assert.Equal(Done, await scenario.ApproveOutlineAsync(thesis));
        foreach (var version in new[] { null, stale })
            Assert.Equal(HttpStatusCode.Conflict, (await scenario.UploadVersionAsync(thesis, version)).Status);
        Assert.Equal(Done, await scenario.UploadAsync(thesis));
    }

    [Fact]
    public async Task Changing_reviewer_notifies_both_reviewers_and_the_council_secretary_only_once()
    {
        var scenario = await CreateAsync(database);
        var thesis = await scenario.PrepareAsync();
        await scenario.CreateCouncilAsync(thesis);
        var (replacement, _) = await scenario.AddPersonAsync("Lecturer");
        Assert.Equal(Done, await scenario.ChooseReviewerAsync(thesis, replacement));
        var version = await scenario.ReadVersionAsync(thesis);
        Assert.Equal(Done, await scenario.ChooseReviewerAsync(thesis, replacement));
        Assert.Equal(version, await scenario.ReadVersionAsync(thesis));
        Assert.Equal(2, (await database.ReadHistoryAsync(thesis)).Count(row => row.Action == "thesis.reviewer_chosen"));
        Task<Guid[]> ReadRecipientsAsync(string kind) => database.ReadAsync<Guid[]>(
            $"SELECT array_agg(user_id ORDER BY user_id) FROM notifications WHERE record_id=@id AND kind='{kind}'", thesis);
        Guid[] chosen = [scenario.ReviewerId, replacement];
        Guid[] told = [scenario.ReviewerId, scenario.SecretaryOfCouncilId];
        Assert.Equal(chosen.ToHashSet(), (await ReadRecipientsAsync("thesis.reviewer_chosen")).ToHashSet());
        Assert.Equal(told.ToHashSet(), (await ReadRecipientsAsync("thesis.reviewer_changed")).ToHashSet());
    }

    [Fact]
    public async Task Late_filter_orders_by_due_date_across_semesters()
    {
        var scenario = await CreateAsync(database);
        var first = await scenario.RegisterAsync();
        var second = await scenario.RegisterAsync(semester: scenario.NextSemester);
        await database.ReadAsync<Guid>("UPDATE thesis_milestones SET due_on=due_on-1 WHERE thesis_id=@id AND step=1 RETURNING thesis_id", first);
        var all = await GetAsync(scenario.Dean, ThesesPath);
        Assert.Equal(second, all.GetProperty("items")[0].GetProperty("id").GetGuid());
        var late = await GetAsync(scenario.Dean, ThesesPath + "?late=true");
        Assert.Equal(2, late.GetProperty("total").GetInt32());
        Assert.Equal([first, second], late.GetProperty("items").EnumerateArray().Select(item => item.GetProperty("id").GetGuid()));
    }

    [Fact]
    public async Task Milestones_are_completed_in_order()
    {
        var scenario = await CreateAsync(database);
        var thesis = await scenario.RegisterAsync();
        Assert.Equal(HttpStatusCode.Conflict, (await scenario.UploadAsync(thesis)).Status);
        Assert.Equal(HttpStatusCode.Conflict, (await scenario.SaveRateAsync(thesis, 5)).Status);

        Assert.Equal(Done, await scenario.ApproveOutlineAsync(thesis));
        Assert.Equal(HttpStatusCode.Conflict, (await scenario.ApproveOutlineAsync(thesis)).Status);
        Assert.Equal(HttpStatusCode.Conflict, (await scenario.SaveRateAsync(thesis, 5)).Status);

        Assert.Equal(Done, await scenario.UploadAsync(thesis));
        Assert.Equal(Done, await scenario.SaveRateAsync(thesis, 5));
        Assert.Equal(HttpStatusCode.Conflict, (await scenario.UploadAsync(thesis)).Status);
        Assert.Equal(4, CurrentStep(await scenario.ReadAsync(thesis)));
        Assert.Equal(HttpStatusCode.NotFound, (await scenario.SaveScoresAsync(thesis)).Status);
    }

    [Fact]
    public async Task A_rate_above_20_percent_stops_the_defence_until_a_corrected_draft_passes()
    {
        var scenario = await CreateAsync(database);
        var thesis = await scenario.RegisterAsync();
        Assert.Equal(Done, await scenario.ApproveOutlineAsync(thesis));
        Assert.Equal(Done, await scenario.UploadAsync(thesis));
        Assert.Equal(Done, await scenario.SaveRateAsync(thesis, 20.01m));

        var blocked = (await scenario.ReadAsync(thesis)).GetProperty("thesis");
        Assert.Equal((3, true, "IN_PROGRESS"), (blocked.GetProperty("step").GetInt32(), blocked.GetProperty("belowDefenceStandard").GetBoolean(),
            blocked.GetProperty("status").GetString()));
        Assert.Equal(HttpStatusCode.Conflict,
            (await WriteAsync(scenario.Head, HttpMethod.Post, CouncilsPath, scenario.Council([thesis]))).Status);

        Assert.Equal(Done, await scenario.UploadAsync(thesis, name: "Bản sửa.pdf"));
        var corrected = await scenario.ReadAsync(thesis);
        Assert.Equal(JsonValueKind.Null, corrected.GetProperty("thesis").GetProperty("plagiarismRate").ValueKind);
        Assert.Equal("Bản sửa.pdf", corrected.GetProperty("milestones")[1].GetProperty("fileName").GetString());
        Assert.Equal(Done, await scenario.SaveRateAsync(thesis, 20));
        Assert.Equal(4, CurrentStep(await scenario.ReadAsync(thesis)));

        Assert.Equal(Done, await scenario.SaveRateAsync(thesis, 35));
        Assert.Equal(3, CurrentStep(await scenario.ReadAsync(thesis)));
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(100.01)]
    [InlineData(12.345)]
    public async Task A_rate_outside_the_range_is_refused(double rate)
    {
        var scenario = await CreateAsync(database);
        Assert.Equal(HttpStatusCode.BadRequest, (await scenario.SaveRateAsync(await scenario.RegisterAsync(), (decimal)rate)).Status);
    }

    [Fact]
    public async Task Only_a_real_pdf_is_kept()
    {
        var scenario = await CreateAsync(database);
        var thesis = await scenario.RegisterAsync();
        Assert.Equal(Done, await scenario.ApproveOutlineAsync(thesis));

        Assert.Equal(HttpStatusCode.BadRequest, (await scenario.UploadAsync(thesis, content: "MZ not a pdf"u8.ToArray())).Status);
        Assert.Equal(HttpStatusCode.BadRequest, (await scenario.UploadAsync(thesis, content: "%PDF-1.7 cut off"u8.ToArray())).Status);
        Assert.Equal(HttpStatusCode.BadRequest, (await scenario.UploadAsync(thesis, name: "draft.exe")).Status);
        Assert.Equal(HttpStatusCode.BadRequest, (await scenario.UploadAsync(thesis, content: [])).Status);
        Assert.Equal(2, CurrentStep(await scenario.ReadAsync(thesis)));
        Assert.Equal(0L, await database.ReadAsync<long>("SELECT count(*) FROM files WHERE uploaded_by=@id", scenario.SupervisorId));

        Assert.Equal(Done, await scenario.UploadAsync(thesis, content: Pdf("mine"), name: "..\\..\\Bản thảo.pdf"));
        var key = await database.ReadAsync<string>("SELECT storage_key FROM files WHERE uploaded_by=@id", scenario.SupervisorId);
        Assert.Matches("^[0-9a-f]{32}\\.pdf$", key);
        Assert.True(File.Exists(Path.Combine(database.FilesFolder.FullName, key)));

        using var answer = await scenario.Dean.GetAsync($"{ThesesPath}/{thesis}/draft", Cancel);
        Assert.Equal(Pdf("mine"), await answer.Content.ReadAsByteArrayAsync(Cancel));
        Assert.Equal("attachment", answer.Content.Headers.ContentDisposition!.DispositionType);
        Assert.Equal("Bản thảo.pdf", answer.Content.Headers.ContentDisposition.FileNameStar);
        Assert.Equal("nosniff", answer.Headers.GetValues("X-Content-Type-Options").Single());
    }

    [Fact]
    public async Task A_large_pdf_is_kept_whole()
    {
        var scenario = await CreateAsync(database);
        var thesis = await scenario.RegisterAsync();
        Assert.Equal(Done, await scenario.ApproveOutlineAsync(thesis));
        // Above the usual limits of ASP.NET Core: 28.6 MB for a request and 128 MB for a form.
        var large = new byte[130 * 1024 * 1024];
        Pdf().CopyTo(large, 0);
        "%%EOF"u8.CopyTo(large.AsSpan(large.Length - 5));

        Assert.Equal(Done, await scenario.UploadAsync(thesis, content: large));
        Assert.Equal((long)large.Length, await database.ReadAsync<long>("SELECT size_bytes FROM files WHERE uploaded_by=@id", scenario.SupervisorId));
    }

    [Fact]
    public async Task A_failed_student_registers_again_only_in_a_later_semester()
    {
        var scenario = await CreateAsync(database);
        var student = await scenario.AddStudentAsync();
        var first = await scenario.RegisterAsync(student);
        Assert.Equal(HttpStatusCode.Conflict, await RegisterAgainAsync(scenario, student, scenario.NextSemester));

        var fail = $"{ThesesPath}/{first}/fail";
        Assert.Equal(HttpStatusCode.BadRequest, (await WriteAsync(scenario.Secretary, HttpMethod.Post, fail, new { reason = " " })).Status);
        Assert.Equal(Done, await WriteAsync(scenario.Secretary, HttpMethod.Post, fail, new { reason = "Không nộp bản thảo", version = await scenario.ReadVersionAsync(first) }));
        Assert.Equal(HttpStatusCode.Conflict, (await scenario.ApproveOutlineAsync(first)).Status);

        Assert.Empty((await GetAsync(scenario.Secretary, $"{ThesesPath}/students?semesterId={scenario.Semester}")).EnumerateArray());
        Assert.Equal(HttpStatusCode.Conflict, await RegisterAgainAsync(scenario, student, scenario.Semester));
        var choice = Assert.Single((await GetAsync(scenario.Secretary, $"{ThesesPath}/students?semesterId={scenario.NextSemester}")).EnumerateArray());
        Assert.Equal("20261", choice.GetProperty("failedSemesterCode").GetString());

        var second = await scenario.RegisterAsync(student, scenario.NextSemester);
        var attempt = Assert.Single((await scenario.ReadAsync(second)).GetProperty("attempts").EnumerateArray());
        Assert.Equal(("FAILED", "Không nộp bản thảo"), (attempt.GetProperty("status").GetString(), attempt.GetProperty("note").GetString()));
        Assert.Equal("FAILED", (await scenario.ReadAsync(first)).GetProperty("thesis").GetProperty("status").GetString());
    }

    [Fact]
    public async Task A_wrong_registration_is_cancelled_and_the_student_registers_again_in_the_same_semester()
    {
        var scenario = await CreateAsync(database);
        var student = await scenario.AddStudentAsync();
        var thesis = await scenario.RegisterAsync(student);
        async Task<HttpStatusCode> CancelAsync(HttpClient browser, Guid id, string? reason) => (await WriteAsync(browser, HttpMethod.Post,
            $"{ThesesPath}/{id}/cancel", new { reason, version = await scenario.ReadVersionAsync(id) })).Status;

        foreach (var browser in new[] { scenario.Supervisor, scenario.Dean })
            Assert.Equal(HttpStatusCode.Forbidden, await CancelAsync(browser, thesis, "Nhầm sinh viên"));
        Assert.Equal(HttpStatusCode.NotFound, await CancelAsync(scenario.OtherHead, thesis, "Nhầm sinh viên"));
        Assert.Equal(HttpStatusCode.BadRequest, await CancelAsync(scenario.Secretary, thesis, " "));
        Assert.Equal(HttpStatusCode.NoContent, await CancelAsync(scenario.Secretary, thesis, "Nhầm sinh viên"));
        Assert.Equal(HttpStatusCode.NotFound, (await WriteAsync(scenario.Supervisor, HttpMethod.Post,
            $"{ThesesPath}/{thesis}/outline-approval", new { })).Status);

        var last = (await database.ReadHistoryAsync(thesis)).Last();
        Assert.Equal(("thesis.cancelled", student), (last.Action, last.Old!.Value.GetProperty("studentId").GetGuid()));
        Assert.Equal("Nhầm sinh viên", last.New!.Value.GetProperty("reason").GetString());
        var message = (await GetAsync(scenario.Supervisor, "/api/v1/notifications")).GetProperty("items")[0];
        Assert.Equal("thesis.cancelled", message.GetProperty("kind").GetString());
        Assert.StartsWith("Đề tài mẫu", message.GetProperty("recordName").GetString());

        var again = await scenario.RegisterAsync(student);
        Assert.Empty((await scenario.ReadAsync(again)).GetProperty("attempts").EnumerateArray());
        Assert.Equal(Done, await scenario.ApproveOutlineAsync(again));
        Assert.Equal(Done, await scenario.UploadAsync(again));
        Assert.Equal(HttpStatusCode.Conflict, await CancelAsync(scenario.Head, again, "Nhầm sinh viên"));
    }

    [Fact]
    public async Task The_dean_undoes_a_recorded_fail_until_the_student_registers_again()
    {
        var scenario = await CreateAsync(database);
        var student = await scenario.AddStudentAsync();
        var thesis = await scenario.RegisterAsync(student);
        Assert.Equal(Done, await scenario.ApproveOutlineAsync(thesis));
        async Task<(HttpStatusCode Status, string? Detail)> FailAsync() =>
            await WriteAsync(scenario.Secretary, HttpMethod.Post, $"{ThesesPath}/{thesis}/fail", new { reason = "Ghi nhầm", version = await scenario.ReadVersionAsync(thesis) });
        async Task<HttpStatusCode> UndoAsync(HttpClient browser) => (await WriteAsync(browser, HttpMethod.Post, $"{ThesesPath}/{thesis}/undo-fail",
            new { reason = "Giáo vụ ghi nhầm", version = await scenario.ReadVersionAsync(thesis) })).Status;

        Assert.Equal(HttpStatusCode.Conflict, await UndoAsync(scenario.Dean));
        Assert.Equal(Done, await FailAsync());
        foreach (var browser in new[] { scenario.Secretary, scenario.Head, scenario.Supervisor })
            Assert.Equal(HttpStatusCode.Forbidden, await UndoAsync(browser));
        Assert.Equal(HttpStatusCode.NoContent, await UndoAsync(scenario.Dean));
        var resumed = await scenario.ReadAsync(thesis);
        Assert.Equal((2, "IN_PROGRESS"), (CurrentStep(resumed), resumed.GetProperty("thesis").GetProperty("status").GetString()));
        Assert.All(resumed.GetProperty("milestones").EnumerateArray(), step => Assert.Equal(JsonValueKind.Null, step.GetProperty("note").ValueKind));
        Assert.Equal("thesis.fail_undone", (await database.ReadHistoryAsync(thesis)).Last().Action);
        Assert.Equal(Done, await scenario.UploadAsync(thesis));

        Assert.Equal(Done, await FailAsync());
        await scenario.RegisterAsync(student, scenario.NextSemester);
        Assert.Equal(HttpStatusCode.Conflict, await UndoAsync(scenario.Dean));
    }

    [Fact]
    public async Task Students_who_left_the_school_cannot_register_but_keep_their_running_thesis()
    {
        var scenario = await CreateAsync(database);
        var choices = $"{ThesesPath}/students?semesterId={scenario.Semester}";
        foreach (var status in new[] { "EXPELLED", "GRADUATED" })
        {
            var student = await scenario.AddStudentAsync();
            Assert.Equal(student, Assert.Single((await GetAsync(scenario.Secretary, choices)).EnumerateArray()).GetProperty("id").GetGuid());
            await database.LeaveSchoolAsync(student, status);
            Assert.Empty((await GetAsync(scenario.Secretary, choices)).EnumerateArray());
            Assert.Equal((HttpStatusCode.Conflict, "Sinh viên đã bị buộc thôi học hoặc đã tốt nghiệp nên không đăng ký khóa luận được."),
                await WriteAsync(scenario.Secretary, HttpMethod.Post, ThesesPath, scenario.Registration(student)));

            var writing = await scenario.AddStudentAsync();
            var thesis = await scenario.RegisterAsync(writing);
            await database.LeaveSchoolAsync(writing, status);
            Assert.Equal(Done, await scenario.ApproveOutlineAsync(thesis));
            Assert.Equal(Done, await scenario.UploadAsync(thesis));
        }
    }

    [Fact]
    public async Task The_supervision_limit_blocks_only_when_it_is_approved()
    {
        var scenario = await CreateAsync(database);
        await scenario.SetSupervisionLimitAsync(1, approved: false);
        await scenario.RegisterAsync();
        await scenario.RegisterAsync();
        var lecturers = $"{ThesesPath}/lecturers?semesterId={scenario.Semester}";
        Assert.Equal(JsonValueKind.Null, (await GetAsync(scenario.Secretary, lecturers)).GetProperty("limit").ValueKind);

        await using (var approve = database.Source.CreateCommand(
            "UPDATE faculty_rules SET value=2, approved_by=@by, approved_at=now() WHERE faculty_id=@faculty"))
        {
            approve.Parameters.AddWithValue("by", scenario.SupervisorId);
            approve.Parameters.AddWithValue("faculty", scenario.Faculty);
            await approve.ExecuteNonQueryAsync(Cancel);
        }
        Assert.Equal(2, (await GetAsync(scenario.Secretary, lecturers)).GetProperty("limit").GetInt32());
        var (status, detail) = await WriteAsync(scenario.Secretary, HttpMethod.Post, ThesesPath,
            scenario.Registration(await scenario.AddStudentAsync()));
        Assert.Equal(HttpStatusCode.Conflict, status);
        Assert.Contains("tối đa 2", detail);
    }

    [Fact]
    public async Task Students_and_lecturers_of_another_faculty_are_refused()
    {
        var scenario = await CreateAsync(database);
        var foreign = await scenario.AddStudentAsync(database.OtherFaculty);
        Assert.Equal(HttpStatusCode.BadRequest, await RegisterAgainAsync(scenario, foreign, scenario.Semester));
        var body = scenario.Registration(await scenario.AddStudentAsync(), supervisor: database.UserFor("Lecturer"));
        Assert.Equal(HttpStatusCode.BadRequest, (await WriteAsync(scenario.Secretary, HttpMethod.Post, ThesesPath, body)).Status);
    }

    private static async Task<string> ReadDeadlineVersionAsync(ThesisScenario scenario)
    {
        var options = await GetAsync(scenario.Secretary, $"{ThesesPath}/options");
        return options.GetProperty("deadlines").EnumerateArray().Single(item =>
            item.GetProperty("semesterId").GetGuid() == scenario.Semester).GetProperty("version").GetString()!;
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Deadlines_respect_a_closed_year_of_the_faculty_or_supervisor(bool facultyClosed)
    {
        var scenario = await CreateAsync(database);
        var thesis = await scenario.RegisterAsync();
        await using var command = database.Source.CreateCommand("""
            INSERT INTO lecturer_workloads (user_id,academic_year,faculty_id,teaching_quota,research_quota,reduction_hours,
                teaching_hours,thesis_hours,research_hours,overtime_hours,approved_by,approved_at)
            VALUES (@person,2026,@faculty,1,1,0,1,1,1,0,@approver,now())
            """);
        command.Parameters.AddWithValue("person", facultyClosed ? scenario.ReviewerId : scenario.SupervisorId);
        command.Parameters.AddWithValue("faculty", facultyClosed ? scenario.Faculty : await database.CreateFacultyAsync());
        command.Parameters.AddWithValue("approver", scenario.SecretaryOfCouncilId);
        await command.ExecuteNonQueryAsync(Cancel);
        string[] dates = ["2098-01-01", "2098-02-01", "2098-03-01", "2098-04-01"];
        var body = new { semesterId = scenario.Semester, dates, version = await ReadDeadlineVersionAsync(scenario) };
        Assert.Equal((HttpStatusCode.Conflict, "Năm học này đã chốt giờ nên không thay đổi được nữa."),
            await WriteAsync(scenario.Secretary, HttpMethod.Put, $"{ThesesPath}/deadlines", body));
        Assert.Equal(Dates, ReadDates(await scenario.ReadAsync(thesis)));
    }

    [Fact]
    public async Task Deadlines_reach_every_open_thesis_and_late_ones_are_found()
    {
        var scenario = await CreateAsync(database);
        var late = await scenario.RegisterAsync();
        var onTime = await scenario.RegisterAsync();
        Assert.Equal(Done, await scenario.ApproveOutlineAsync(onTime));
        var list = await GetAsync(scenario.Secretary, $"{ThesesPath}?late=true");
        Assert.Equal(late, Assert.Single(list.GetProperty("items").EnumerateArray()).GetProperty("id").GetGuid());
        Assert.Equal((1, 1), (list.GetProperty("counts").GetProperty("late").GetInt32(), list.GetProperty("counts").GetProperty("steps")[1].GetInt32()));

        string[] dates = ["2098-01-01", "2098-02-01", "2098-03-01", "2098-04-01"];
        var body = new { semesterId = scenario.Semester, dates, version = await ReadDeadlineVersionAsync(scenario) };
        var latest = await database.ReadAsync<DateTime>("""
            SELECT max(m.updated_at) FROM thesis_milestones m JOIN theses t ON t.id=m.thesis_id
            WHERE t.supervisor_id=@id AND t.status='IN_PROGRESS'
            """, scenario.SupervisorId);
        Assert.Equal(new DateTimeOffset(latest), DateTimeOffset.Parse(body.version, System.Globalization.CultureInfo.InvariantCulture));
        var path = $"{ThesesPath}/deadlines";
        Assert.Equal(HttpStatusCode.Conflict, (await WriteAsync(scenario.Secretary, HttpMethod.Put, path, new { body.semesterId, dates })).Status);
        Assert.Equal(HttpStatusCode.OK, (await WriteAsync(scenario.Secretary, HttpMethod.Put, path, body)).Status);
        Assert.NotEqual(body.version, await ReadDeadlineVersionAsync(scenario));
        Assert.Equal(HttpStatusCode.Conflict, (await WriteAsync(scenario.Secretary, HttpMethod.Put, path, body)).Status);
        Assert.Equal(dates, ReadDates(await scenario.ReadAsync(late)));
        Assert.Equal<string[]>([Dates[0], .. dates[1..]], ReadDates(await scenario.ReadAsync(onTime)));
        Assert.Equal(dates, ReadDates(await scenario.ReadAsync(await scenario.RegisterAsync())));

        var backwards = new { semesterId = scenario.Semester, dates = Enumerable.Reverse(dates) };
        Assert.Equal(HttpStatusCode.BadRequest, (await WriteAsync(scenario.Secretary, HttpMethod.Put, $"{ThesesPath}/deadlines", backwards)).Status);
    }

    [Fact]
    public async Task An_old_page_cannot_overwrite_a_newer_change()
    {
        var scenario = await CreateAsync(database);
        var thesis = await scenario.RegisterAsync();
        var version = await scenario.ReadVersionAsync(thesis);
        object Topic(string title) => new { titleVi = title, titleEn = "Topic", supervisorId = scenario.SupervisorId, version };

        var results = await Task.WhenAll(
            WriteAsync(scenario.Secretary, HttpMethod.Put, $"{ThesesPath}/{thesis}", Topic("Một")),
            WriteAsync(scenario.Head, HttpMethod.Put, $"{ThesesPath}/{thesis}", Topic("Hai")));
        Assert.Equal([HttpStatusCode.NoContent, HttpStatusCode.Conflict], results.Select(result => result.Status).Order());
        Assert.Equal(HttpStatusCode.Conflict, (await WriteAsync(scenario.Head, HttpMethod.Put, $"{ThesesPath}/{thesis}",
            new { titleVi = "Ba", titleEn = "Topic", supervisorId = scenario.SupervisorId })).Status);
    }

    [Fact]
    public async Task Two_registrations_of_one_student_at_once_give_one_thesis()
    {
        var scenario = await CreateAsync(database);
        var body = scenario.Registration(await scenario.AddStudentAsync());
        var results = await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => WriteAsync(scenario.Secretary, HttpMethod.Post, ThesesPath, body)));
        Assert.Single(results, result => result.Status == HttpStatusCode.OK);
        Assert.Equal(3, results.Count(result => result.Status == HttpStatusCode.Conflict));
    }

    private static async Task<HttpStatusCode> RegisterAgainAsync(ThesisScenario scenario, Guid student, Guid semester) =>
        (await WriteAsync(scenario.Secretary, HttpMethod.Post, ThesesPath, scenario.Registration(student, semester))).Status;

    private static string[] ReadDates(JsonElement detail) =>
        [.. detail.GetProperty("milestones").EnumerateArray().Select(milestone => milestone.GetProperty("dueOn").GetString()!)];
}
