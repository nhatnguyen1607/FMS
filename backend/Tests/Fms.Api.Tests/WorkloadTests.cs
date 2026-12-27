using System.Net;
using System.Text.Json;
using static Fms.Api.Tests.WorkloadScenario;

namespace Fms.Api.Tests;

public sealed class WorkloadTests(DatabaseFixture database)
{
    [Fact]
    public async Task Department_rates_keep_the_whole_year_and_exclude_unknown_values()
    {
        var scenario = await CreateAsync(database);
        await scenario.FinishYearAsync();
        var page = await ReadListAsync(scenario.Dean, "&state=BELOW&pageSize=1");
        var groups = page.GetProperty("departments");
        Assert.Equal(scenario.Department, groups[0].GetProperty("id").GetGuid());
        Assert.Equal(1, groups[0].GetProperty("short").GetInt32());
        Assert.Equal(65m, groups[0].GetProperty("teaching").GetProperty("percent").GetDecimal());
        Assert.Equal(60m, groups[0].GetProperty("research").GetProperty("percent").GetDecimal());
        Assert.Equal(JsonValueKind.Null, groups[1].GetProperty("id").ValueKind);
        Assert.Equal(32.5m, page.GetProperty("faculty").GetProperty("teaching").GetProperty("percent").GetDecimal());
        Assert.Equal(150m, page.GetProperty("counts").GetProperty("missingHours").GetDecimal());
        Assert.Equal(Done, await scenario.CloseAsync());
        var closed = await ReadListAsync(scenario.Dean, "&overloaded=true");
        var saved = closed.GetProperty("departments")[0];
        Assert.Equal(65m, saved.GetProperty("teaching").GetProperty("percent").GetDecimal());
        Assert.Equal(60m, saved.GetProperty("research").GetProperty("percent").GetDecimal());
        Assert.Equal(0, closed.GetProperty("total").GetInt32());
    }

    [Fact]
    public async Task Only_the_dean_can_find_overloads_in_descending_share_order()
    {
        var s = await CreateAsync(database);
        var (other, _) = await s.AddPersonAsync("Lecturer");
        await s.SetQuotaAsync(s.LecturerId, 35);
        await s.SetQuotaAsync(other, 30);
        await s.AddClassAsync();
        var (_, section) = await s.AddClassAsync();
        await using var change = database.Source.CreateCommand("UPDATE teaching_assignments SET lecturer_id=@id WHERE section_id=@section");
        change.Parameters.AddWithValue("id", other);
        change.Parameters.AddWithValue("section", section);
        await change.ExecuteNonQueryAsync(TestContext.Current.CancellationToken);
        await s.DecideRulesAsync();
        var list = await ReadListAsync(s.Dean);
        Assert.Equal(5, list.GetProperty("total").GetInt32());
        Assert.Equal(3, list.GetProperty("faculty").GetProperty("teaching").GetProperty("incomplete").GetInt32());
        Assert.Equal(2, list.GetProperty("counts").GetProperty("overloaded").GetInt32());
        var page = await ReadListAsync(s.Dean, "&overloaded=true");
        Assert.Equal(2, page.GetProperty("total").GetInt32());
        Assert.Equal(list.GetProperty("counts").GetRawText(), page.GetProperty("counts").GetRawText());
        Assert.Equal([other, s.LecturerId], page.GetProperty("items").EnumerateArray().Select(row => row.GetProperty("person").GetProperty("id").GetGuid()));
        var head = await ReadListAsync(s.Head);
        Assert.False(head.TryGetProperty("departments", out _));
        Assert.False(head.TryGetProperty("faculty", out _));
        Assert.Equal(JsonValueKind.Null, head.GetProperty("counts").GetProperty("overloaded").ValueKind);
        var url = $"{WorkloadsPath}?academicYear={Year}&overloaded=";
        Assert.Equal(HttpStatusCode.Forbidden, await ResearchScenario.StatusAsync(s.Head, url + "true"));
        Assert.Equal(HttpStatusCode.BadRequest, await ResearchScenario.StatusAsync(s.Dean, url + "yes"));
    }

    [Fact]
    public async Task People_short_of_hours_are_the_ones_the_list_shows()
    {
        var s = await CreateAsync(database);
        await s.SetEveryQuotaAsync();
        Assert.Equal(0, (await ReadListAsync(s.Dean)).GetProperty("faculty").GetProperty("short").GetInt32());
        await s.DecideRulesAsync();
        var below = await ReadListAsync(s.Dean, "&state=BELOW");
        Assert.NotEqual(0, below.GetProperty("total").GetInt32());
        Assert.Equal(below.GetProperty("total").GetInt32(), below.GetProperty("faculty").GetProperty("short").GetInt32());
    }

    [Fact]
    public async Task Zero_reduced_quota_has_no_percentage()
    {
        var s = await CreateAsync(database);
        await s.SetQuotaAsync(s.LecturerId, 10);
        await s.DecideRulesAsync();
        var teaching = (await ReadListAsync(s.Dean)).GetProperty("departments")[0].GetProperty("teaching");
        Assert.Equal(1, teaching.GetProperty("incomplete").GetInt32());
        foreach (var field in new[] { "hours", "quota", "percent" })
            Assert.Equal(JsonValueKind.Null, teaching.GetProperty(field).ValueKind);
    }

    [Fact]
    public async Task Hours_are_added_up_and_research_never_makes_up_for_teaching()
    {
        var scenario = await CreateAsync(database);
        await scenario.FinishYearAsync();
        var own = await ReadOwnAsync(scenario.Lecturer);
        // 45 + 20 hours against 60 - 10, and 60% of 100 hours of research.
        Assert.Equal("60/10/50/45/20/60/15", Numbers(own));
        Assert.Equal(("MET", 0m), (own.GetProperty("state").GetString(), own.GetProperty("missingHours").GetDecimal()));
        Assert.Equal(["TEACHING", "THESIS", "RESEARCH"], own.GetProperty("items").EnumerateArray().Select(item => item.GetProperty("part").GetString()));

        var head = await ReadOwnAsync(scenario.Head);
        Assert.Equal("60/10/50/0/0/0/0", Numbers(head));
        Assert.Equal(("BELOW", 50m), (head.GetProperty("state").GetString(), head.GetProperty("missingHours").GetDecimal()));
    }

    [Fact]
    public async Task Missing_numbers_are_named_and_never_zero()
    {
        var scenario = await CreateAsync(database);
        await scenario.AddClassAsync();
        await scenario.AddThesisAsync();
        await scenario.AddOutputAsync();
        var own = await ReadOwnAsync(scenario.Lecturer);
        Assert.Equal("//////", Numbers(own));
        Assert.Equal("INCOMPLETE", own.GetProperty("state").GetString());
        Assert.Equal(["QUOTA", "HOURS_PER_CREDIT", "K_SIZE", "K_LANG_VI", "THESIS_HOURS", "RESEARCH_HOURS_SCOPUS", "LEAD_AUTHOR_SHARE"], Missing(own));

        await scenario.SetQuotaAsync(scenario.LecturerId);
        Assert.Equal(Done, await SaveRulesAsync(scenario.Secretary, AllRules()));
        Assert.Equal("60/10/50////", Numbers(await ReadOwnAsync(scenario.Lecturer)));
    }

    [Fact]
    public async Task Unfinished_work_does_not_count()
    {
        var scenario = await CreateAsync(database);
        await scenario.AddClassAsync("DEPT_PROPOSED");
        await scenario.AddThesisAsync(score: null);
        await scenario.AddOutputAsync(approved: false);
        await scenario.SetEveryQuotaAsync();
        await scenario.DecideRulesAsync();
        var own = await ReadOwnAsync(scenario.Lecturer);
        Assert.Equal("60/10/50/0/0/0/0", Numbers(own));
        Assert.Empty(own.GetProperty("items").EnumerateArray());
    }

    [Fact]
    public async Task Only_the_dean_sees_quotas_of_others()
    {
        var scenario = await CreateAsync(database);
        await scenario.FinishYearAsync();
        var (outsider, _) = await scenario.AddPersonAsync("Lecturer");

        var all = await ReadListAsync(scenario.Dean);
        Assert.Equal(5, all.GetProperty("total").GetInt32());
        Assert.Equal("60/10/50/45/20/60/15", Numbers(RowOf(all, scenario.LecturerId)));

        var department = await ReadListAsync(scenario.Head);
        Assert.Equal(2, department.GetProperty("total").GetInt32());
        Assert.All(department.GetProperty("items").EnumerateArray(), row => Assert.Equal(JsonValueKind.Null, row.GetProperty("numbers").ValueKind));
        Assert.Equal(JsonValueKind.Null, department.GetProperty("year").ValueKind);
        Assert.Equal(0, RowOf(department, scenario.LecturerId).GetProperty("missingHours").GetDecimal());
        Assert.DoesNotContain($"{outsider}", department.ToString());

        foreach (var browser in new[] { scenario.ViceDean, scenario.Lecturer, scenario.Secretary, database.Admin })
            Assert.Equal(HttpStatusCode.Forbidden, await ResearchScenario.StatusAsync(browser, $"{WorkloadsPath}?academicYear={Year}"));
        Assert.Equal(0, (await ReadListAsync(database.Dean, $"&search={scenario.LecturerId}")).GetProperty("total").GetInt32());
    }

    [Fact]
    public async Task Own_hours_are_for_academic_roles()
    {
        var scenario = await CreateAsync(database);
        foreach (var browser in new[] { scenario.Dean, scenario.ViceDean, scenario.Head, scenario.Lecturer })
            Assert.Equal(HttpStatusCode.OK, await ResearchScenario.StatusAsync(browser, $"{OwnPath}?academicYear={Year}"));
        foreach (var browser in new[] { scenario.Secretary, database.Admin })
            Assert.Equal(HttpStatusCode.Forbidden, await ResearchScenario.StatusAsync(browser, $"{OwnPath}?academicYear={Year}"));
    }

    [Fact]
    public async Task The_list_is_filtered_and_paged()
    {
        var scenario = await CreateAsync(database);
        await scenario.FinishYearAsync();
        Assert.Equal(1, await TotalAsync("&state=MET"));
        Assert.Equal(3, await TotalAsync("&state=BELOW"));
        Assert.Equal(0, await TotalAsync("&state=INCOMPLETE"));
        Assert.Equal(2, await TotalAsync($"&departmentId={scenario.Department}"));
        Assert.Equal(1, await TotalAsync("&search=-lecturer-"));
        var page = await ReadListAsync(scenario.Dean, "&pageSize=3&page=2");
        Assert.Equal((4, 1), (page.GetProperty("total").GetInt32(), page.GetProperty("items").GetArrayLength()));
        Assert.Equal(HttpStatusCode.BadRequest, await ResearchScenario.StatusAsync(scenario.Dean, $"{WorkloadsPath}?academicYear={Year}&state=OTHER"));

        async Task<int> TotalAsync(string filters) => (await ReadListAsync(scenario.Dean, filters)).GetProperty("total").GetInt32();
    }

    [Fact]
    public async Task A_year_with_gaps_or_open_work_cannot_be_closed()
    {
        var scenario = await CreateAsync(database);
        await scenario.AddClassAsync("DEPT_PROPOSED");
        await scenario.AddThesisAsync(score: null);
        await scenario.AddOutputAsync(approved: false);
        var (status, detail) = await scenario.CloseAsync();
        Assert.Equal(HttpStatusCode.Conflict, status);
        string[] problems = ["Khoa chưa có hệ số nào được duyệt cho năm học này.", "4 giảng viên còn thiếu số liệu.", "1 bản phân công giảng dạy chưa được duyệt.", "1 khóa luận chưa có kết quả.",
            "1 công trình nghiên cứu đang chờ xác nhận hoặc duyệt."];
        Assert.All(problems, problem => Assert.Contains(problem, detail));
        Assert.Equal(problems.Order(), (await ReadListAsync(scenario.Dean)).GetProperty("year").GetProperty("problems").EnumerateArray()
            .Select(problem => problem.GetString()!).Order());

        Assert.Contains("Năm học kết thúc ngày 20/06/2027.", (await scenario.CloseAsync(year: 2026)).Detail);
    }

    [Fact]
    public async Task A_year_stays_open_until_both_semesters_were_received()
    {
        const short year = 2019;
        const string problem = "Chưa nhận được học kỳ 2 năm học 2019–2020 từ Phòng Đào tạo.";
        var scenario = await CreateAsync(database);
        await scenario.RunAsync("INSERT INTO semesters (code,academic_year,starts_on,ends_on) VALUES ('20191',2019,'2019-08-19','2020-01-19')");
        await scenario.SetEveryQuotaAsync(year);
        await scenario.RunAsync($"INSERT INTO faculty_rules (faculty_id,academic_year,kind,code,value,approved_by,approved_at) VALUES ('{scenario.Faculty}',{year},'COEFFICIENT','K_LANG_VI',1,'{scenario.LecturerId}',now())");
        Assert.Equal((HttpStatusCode.Conflict, $"Chưa chốt được năm học. {problem}"), await scenario.CloseAsync(year: year));

        await scenario.RunAsync("INSERT INTO semesters (code,academic_year,starts_on,ends_on) VALUES ('20192',2019,'2020-02-03','2020-06-21')");
        Assert.Equal(Done, await scenario.CloseAsync(year: year));
    }

    [Fact]
    public async Task A_year_without_an_approved_coefficient_cannot_be_closed()
    {
        const string problem = "Khoa chưa có hệ số nào được duyệt cho năm học này.";
        var scenario = await CreateAsync(database);
        await scenario.SetEveryQuotaAsync();
        Assert.Equal((HttpStatusCode.Conflict, $"Chưa chốt được năm học. {problem}"), await scenario.CloseAsync());

        Assert.Equal(Done, await SaveRulesAsync(scenario.Secretary, AllRules()));
        Assert.Equal([problem], (await ReadListAsync(scenario.Dean)).GetProperty("year").GetProperty("problems").EnumerateArray()
            .Select(found => found.GetString()));
        Assert.Equal(Done, await ApproveRulesAsync(scenario.Dean));
        Assert.Equal(Done, await scenario.CloseAsync());
    }

    [Fact]
    public async Task A_class_without_a_plan_keeps_the_year_open()
    {
        var scenario = await CreateAsync(database);
        await scenario.FinishYearAsync();
        var received = await scenario.ReadAsync<Guid>($"""
            INSERT INTO received_sections (semester_id,course_id,class_code,student_count,language,class_type,sessions)
            SELECT '{scenario.Semester}',id,left(code,20) || '-new',40,'VI','STANDARD','[]' FROM courses WHERE department_id='{scenario.Department}' LIMIT 1
            RETURNING id
            """);
        Assert.Contains("1 lớp học phần chưa có trong bản phân công nào.", (await scenario.CloseAsync()).Detail);
        await scenario.RunAsync($"DELETE FROM received_sections WHERE id='{received}'");
        Assert.Equal(Done, await scenario.CloseAsync());
    }

    [Fact]
    public async Task Only_the_dean_closes_a_year()
    {
        var scenario = await CreateAsync(database);
        await scenario.FinishYearAsync();
        foreach (var browser in new[] { scenario.ViceDean, scenario.Head, scenario.Lecturer, scenario.Secretary, database.Admin })
            Assert.Equal(HttpStatusCode.Forbidden, (await scenario.CloseAsync(browser)).Status);
        Assert.Equal(HttpStatusCode.BadRequest,
            (await ThesisScenario.WriteAsync(scenario.Dean, HttpMethod.Post, $"{WorkloadsPath}/close", new { academicYear = Year }, false)).Status);
        Assert.Equal(Done, await scenario.CloseAsync());
        Assert.Equal(HttpStatusCode.Conflict, (await scenario.CloseAsync()).Status);
        var record = await scenario.ReadAsync<Guid>($"SELECT id FROM lecturer_workloads WHERE user_id='{scenario.LecturerId}'");
        Assert.Equal("workload.closed", Assert.Single(await database.ReadHistoryAsync(record)).Action);
    }

    [Fact]
    public async Task Nothing_that_counts_for_a_closed_year_can_change()
    {
        var scenario = await CreateAsync(database);
        await scenario.FinishYearAsync();
        var (plan, section) = await scenario.AddClassAsync();
        await scenario.DecideRulesAsync(AllRules(hoursPerCredit: 10));
        var thesis = await scenario.ReadAsync<Guid>($"SELECT id FROM theses WHERE supervisor_id='{scenario.LecturerId}'");
        var output = await scenario.ReadAsync<Guid>($"SELECT id FROM research_outputs WHERE declared_by='{scenario.LecturerId}'");
        Assert.Equal(Done, await scenario.CloseAsync());
        var closed = Numbers(await ReadOwnAsync(scenario.Lecturer));

        const string problem = "Năm học này đã chốt giờ nên không thay đổi được nữa.";
        Assert.Equal((HttpStatusCode.Conflict, problem), await SaveRulesAsync(scenario.Secretary, AllRules()));
        Assert.Equal((HttpStatusCode.Conflict, problem), await ThesisScenario.WriteAsync(scenario.Dean, HttpMethod.Post,
            $"{TeachingScenario.PlansPath}/{plan}/reopen", new { reason = "Đổi giảng viên" }));
        await scenario.RunAsync($"UPDATE teaching_plans SET status='DRAFT',review_note='x' WHERE id='{plan}'");
        var planVersion = await database.ReadAsync<DateTime>("SELECT updated_at FROM teaching_plans WHERE id=@id", plan);
        Assert.Equal((HttpStatusCode.Conflict, problem), await TeachingScenario.WriteAsync(scenario.Head, HttpMethod.Put,
            $"{TeachingScenario.SectionsPath}/{section}/assignments", new { version = planVersion }));
        await scenario.RunAsync($"UPDATE teaching_plans SET status='DEAN_APPROVED',review_note=NULL WHERE id='{plan}'");
        var version = (await ThesisScenario.GetAsync(scenario.Dean, $"{ResearchScenario.OutputsPath}/{output}")).GetProperty("version").GetString();
        Assert.Equal((HttpStatusCode.Conflict, problem), await ThesisScenario.WriteAsync(scenario.Dean, HttpMethod.Post,
            $"{ResearchScenario.OutputsPath}/{output}/return", new { reason = "Sai loại", version }));
        var (status, body) = await ResearchScenario.DeclareAsync(scenario.Lecturer, ResearchScenario.Declaration("Bài mới", year: "2020"));
        Assert.Equal((HttpStatusCode.Conflict, problem), (status, body!.Value.GetProperty("detail").GetString()));
        var student = await scenario.ReadAsync<Guid>($"""
            INSERT INTO students (faculty_id,student_code,full_name) VALUES ('{scenario.Faculty}','S{plan.ToString()[..12]}','Sinh viên') RETURNING id
            """);
        Assert.Equal((HttpStatusCode.Conflict, problem), await ThesisScenario.WriteAsync(scenario.Secretary, HttpMethod.Post, ThesisScenario.ThesesPath, new
        {
            studentId = student, semesterId = scenario.Semester, departmentId = scenario.Department, supervisorId = scenario.LecturerId,
            titleVi = "Đề tài", titleEn = "Topic", deadlines = ThesisScenario.Dates,
        }));

        // Not even a change behind the back of the rules moves the saved numbers.
        await scenario.RunAsync($"DELETE FROM theses WHERE id='{thesis}'");
        await scenario.RunAsync($"UPDATE faculty_rules SET value=1 WHERE faculty_id='{scenario.Faculty}'");
        Assert.Equal(closed, Numbers(await ReadOwnAsync(scenario.Lecturer)));
        var list = await ReadListAsync(scenario.Dean);
        Assert.Equal(closed, Numbers(RowOf(list, scenario.LecturerId)));
        Assert.Equal(JsonValueKind.String, list.GetProperty("year").GetProperty("closedAt").ValueKind);
    }

    [Fact]
    public async Task A_council_of_a_closed_year_keeps_its_theses()
    {
        var scenario = await CreateAsync(database);
        await scenario.FinishYearAsync();
        var thesis = await scenario.AddThesisAsync(score: null, status: "FAILED");
        var council = await scenario.ReadAsync<Guid>($"""
            INSERT INTO thesis_councils (department_id,semester_id,name,status,reviewed_by,reviewed_at)
            VALUES ('{scenario.Department}','{scenario.Semester}','Hội đồng 1','DEAN_APPROVED','{scenario.LecturerId}',now()) RETURNING id
            """);
        await scenario.RunAsync($"UPDATE theses SET council_id='{council}' WHERE id='{thesis}'");
        Assert.Equal(Done, await scenario.CloseAsync());

        var closed = (HttpStatusCode.Conflict, "Năm học này đã chốt giờ nên không thay đổi được nữa.");
        var path = $"{ThesisScenario.CouncilsPath}/{council}";
        Assert.Equal(closed, await ThesisScenario.WriteAsync(scenario.Dean, HttpMethod.Post, $"{path}/reopen",
            new { reason = "Đổi phòng", version = await ReadVersionAsync() }));
        await scenario.RunAsync($"UPDATE thesis_councils SET status='DRAFT' WHERE id='{council}'");
        Assert.Equal(closed, await ThesisScenario.WriteAsync(scenario.Head, HttpMethod.Put, path, Content(await ReadVersionAsync())));
        Assert.Equal(closed, await ThesisScenario.WriteAsync(scenario.Head, HttpMethod.Post, ThesisScenario.CouncilsPath, Content(null)));
        Assert.Equal(council, await scenario.ReadAsync<Guid>($"SELECT council_id FROM theses WHERE id='{thesis}'"));

        async Task<string?> ReadVersionAsync() => (await ThesisScenario.GetAsync(scenario.Head, path)).GetProperty("version").GetString();
        object Content(string? version) => new
        {
            semesterId = scenario.Semester, name = "Hội đồng 2", members = Array.Empty<object>(), thesisIds = Array.Empty<Guid>(), version,
        };
    }

    [Fact]
    public async Task A_closed_year_keeps_its_lecturers()
    {
        var scenario = await CreateAsync(database);
        await scenario.FinishYearAsync();
        Assert.Equal(Done, await scenario.CloseAsync());
        await scenario.AddPersonAsync("Lecturer", membership: scenario.Department);
        await scenario.RunAsync($"UPDATE users SET status='BLOCKED' WHERE id='{scenario.LecturerId}'");
        Assert.Equal(4, (await ReadListAsync(scenario.Dean)).GetProperty("total").GetInt32());
    }

    private static JsonElement RowOf(JsonElement page, Guid lecturer) =>
        page.GetProperty("items").EnumerateArray().Single(row => row.GetProperty("person").GetProperty("id").GetGuid() == lecturer);

    private static IEnumerable<string?> Missing(JsonElement workload) =>
        workload.GetProperty("missing").EnumerateArray().Select(code => code.GetString());

    /// <summary>Quota, reduction, research quota, teaching, theses, research and overtime. A missing number is empty.</summary>
    private static string Numbers(JsonElement workload) => string.Join('/', new[]
    {
        "teachingQuota", "reductionHours", "researchQuota", "teachingHours", "thesisHours", "researchHours", "overtimeHours",
    }.Select(name => workload.GetProperty("numbers").GetProperty(name)).Select(value =>
        value.ValueKind == JsonValueKind.Null ? "" : value.GetDecimal().ToString("0.##", System.Globalization.CultureInfo.InvariantCulture)));
}
