using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;
using Fms.Shared.Infrastructure;
using Fms.Shared.Interfaces;
using Microsoft.Extensions.DependencyInjection;
using NpgsqlTypes;
using static Fms.Api.Tests.ThesisScenario;

namespace Fms.Api.Tests;

public sealed class MessageHistoryTests(DatabaseFixture database)
{
    private const string Notifications = "/api/v1/notifications";
    private const string History = "/api/v1/audit-logs";
    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Every_active_role_can_read_its_messages_but_only_admin_can_read_history()
    {
        RequireDatabase();
        using var guest = database.CreateBrowser();
        using var anonymous = await guest.GetAsync(Notifications, Cancel);
        Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);
        using var anonymousCount = await guest.GetAsync($"{Notifications}/unread-count", Cancel);
        Assert.Equal(HttpStatusCode.Unauthorized, anonymousCount.StatusCode);
        using var anonymousHistory = await guest.GetAsync(History, Cancel);
        Assert.Equal(HttpStatusCode.Unauthorized, anonymousHistory.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, await DatabaseFixture.WriteAsync(guest, HttpMethod.Post, $"{Notifications}/read-all"));
        Assert.Equal(HttpStatusCode.Unauthorized, await DatabaseFixture.WriteAsync(guest, HttpMethod.Post, $"{Notifications}/{Guid.NewGuid()}/read"));

        foreach (var role in new[] { "Admin", "Dean", "ViceDean", "DepartmentHead", "Lecturer", "Secretary" })
        {
            var user = await database.CreateAccountAsync($"messages-{Guid.NewGuid():N}", role,
                department: role == "DepartmentHead" ? database.OwnDepartment : null, portfolio: role == "ViceDean" ? "research" : null);
            using var browser = database.SignIn(user);
            var id = await AddNotificationAsync(user, "users", user, DateTime.UtcNow);
            Assert.Single((await GetAsync(browser, Notifications)).GetProperty("items").EnumerateArray());
            Assert.Equal(1, (await GetAsync(browser, $"{Notifications}/unread-count")).GetProperty("unread").GetInt32());
            Assert.Equal(Done, await WriteAsync(browser, HttpMethod.Post, $"{Notifications}/{id}/read"));
            Assert.Equal(Done, await WriteAsync(browser, HttpMethod.Post, $"{Notifications}/read-all"));
            using var history = await browser.GetAsync(History, Cancel);
            Assert.Equal(role == "Admin" ? HttpStatusCode.OK : HttpStatusCode.Forbidden, history.StatusCode);
        }
    }

    [Fact]
    public async Task Notifications_keep_the_first_read_time_and_page_only_the_recipients_messages()
    {
        var scenario = await SyllabusScenario.CreateAsync(database);
        var (person, browser) = await scenario.AddPersonAsync("Secretary");
        using var recipient = browser;
        var (other, otherBrowser) = await scenario.AddPersonAsync("Secretary");
        using var outsider = otherBrowser;
        var syllabus = await scenario.CreateDraftAsync();
        var deleted = Guid.NewGuid();
        var at = new DateTime(2098, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        var older = await AddNotificationAsync(person, "theses", deleted, at.AddDays(-1));
        var newer = await AddNotificationAsync(person, "syllabuses", syllabus, at);
        var foreign = await AddNotificationAsync(other, "syllabuses", syllabus, at);
        var row = Assert.Single((await GetAsync(recipient, $"{Notifications}?state=unread&pageSize=1")).GetProperty("items").EnumerateArray());
        Assert.Equal(newer, row.GetProperty("id").GetGuid());
        Assert.Equal(scenario.Course, row.GetProperty("openId").GetGuid());
        Assert.Matches(@"^Học phần \(.+\), phiên bản 1$", row.GetProperty("recordName").GetString());

        var second = await GetAsync(recipient, $"{Notifications}?page=2&pageSize=1");
        Assert.Equal(2, second.GetProperty("total").GetInt32());
        Assert.Equal(2, second.GetProperty("unread").GetInt32());
        row = Assert.Single(second.GetProperty("items").EnumerateArray());
        Assert.Equal(older, row.GetProperty("id").GetGuid());
        Assert.Equal(deleted, row.GetProperty("openId").GetGuid());
        Assert.Equal(JsonValueKind.Null, row.GetProperty("recordName").ValueKind);

        var read = $"{Notifications}/{newer}/read";
        Assert.Equal(HttpStatusCode.BadRequest, (await WriteAsync(recipient, HttpMethod.Post, read, includeHeader: false)).Status);
        Assert.Equal(HttpStatusCode.BadRequest, (await WriteAsync(recipient, HttpMethod.Post, $"{Notifications}/read-all", includeHeader: false)).Status);
        Assert.Equal(HttpStatusCode.NotFound, (await WriteAsync(recipient, HttpMethod.Post, $"{Notifications}/{foreign}/read")).Status);
        Assert.Equal(HttpStatusCode.NotFound, (await WriteAsync(recipient, HttpMethod.Post, $"{Notifications}/{Guid.NewGuid()}/read")).Status);
        Assert.Equal(Done, await WriteAsync(recipient, HttpMethod.Post, read));
        var first = await database.ReadAsync<DateTime>("SELECT read_at FROM notifications WHERE id=@id", newer);
        Assert.Equal(Done, await WriteAsync(recipient, HttpMethod.Post, read));
        Assert.Equal(first, await database.ReadAsync<DateTime>("SELECT read_at FROM notifications WHERE id=@id", newer));
        Assert.Equal(1, (await GetAsync(recipient, $"{Notifications}?state=unread")).GetProperty("total").GetInt32());
        Assert.Equal(Done, await WriteAsync(recipient, HttpMethod.Post, $"{Notifications}/read-all"));
        Assert.Equal(0, (await GetAsync(recipient, $"{Notifications}/unread-count")).GetProperty("unread").GetInt32());
        Assert.Equal(1, (await GetAsync(outsider, $"{Notifications}/unread-count")).GetProperty("unread").GetInt32());
        Assert.Equal(0L, await database.ReadAsync<long>("SELECT count(*) FROM audit_logs WHERE user_id=@id", person));
    }

    [Fact]
    public async Task History_filters_literal_search_and_both_Vietnam_day_boundaries()
    {
        RequireDatabase();
        var marker = $"audit-{Guid.NewGuid():N}";
        var user = await database.CreateAccountAsync(marker + "%_\\", email: marker + "@example.test");
        var other = await database.CreateAccountAsync(marker + "xyz");
        var missing = Guid.NewGuid();
        var unknown = Guid.NewGuid();
        var start = new DateTime(2098, 1, 2, 17, 0, 0, DateTimeKind.Utc);
        await AddAuditAsync(user, "departments", database.OwnDepartment, start.AddTicks(-10));
        await AddAuditAsync(user, "departments", database.OwnDepartment, start);
        var last = await AddAuditAsync(user, "departments", missing, start.AddDays(1).AddTicks(-10),
            JsonSerializer.Serialize(new { nested = new[] { user, database.OwnFaculty, unknown } }));
        await AddAuditAsync(user, "departments", database.OwnDepartment, start.AddDays(1));
        await AddAuditAsync(other, "departments", database.OwnDepartment, start.AddHours(1));

        var search = Uri.EscapeDataString((marker + "%_\\").ToUpperInvariant());
        var dates = "&from=2098-01-03&to=2098-01-03";
        var query = $"{History}?search={search}&recordType=departments&source=person{dates}&pageSize=1";
        var page = await GetAsync(database.Admin, query);
        Assert.Equal(2, page.GetProperty("total").GetInt32());
        var row = Assert.Single(page.GetProperty("items").EnumerateArray());
        Assert.Equal(last, row.GetProperty("id").GetGuid());
        Assert.Equal(user, row.GetProperty("person").GetProperty("id").GetGuid());
        Assert.Equal(marker + "@example.test", row.GetProperty("person").GetProperty("email").GetString());
        Assert.Equal("192.0.2.1", row.GetProperty("ipAddress").GetString());
        Assert.Equal(JsonValueKind.Null, row.GetProperty("recordName").ValueKind);
        Assert.Equal(unknown, row.GetProperty("newValue").GetProperty("nested")[2].GetGuid());
        Assert.StartsWith(marker + "%_\\", row.GetProperty("names").GetProperty(user.ToString()).GetString(), StringComparison.Ordinal);
        Assert.Equal(2, row.GetProperty("names").EnumerateObject().Count());
        var next = await GetAsync(database.Admin, query + "&page=2");
        Assert.NotNull(Assert.Single(next.GetProperty("items").EnumerateArray()).GetProperty("recordName").GetString());
        var email = await GetAsync(database.Admin, $"{History}?search={marker}%40example.test{dates}");
        Assert.Equal(2, email.GetProperty("total").GetInt32());

        await AddAuditAsync(null, "lecturer_workloads", unknown, start, JsonSerializer.Serialize(new { quota = 123, user }));
        row = Assert.Single((await GetAsync(database.Admin, $"{History}?recordType=lecturer_workloads&source=system{dates}"))
            .GetProperty("items").EnumerateArray());
        Assert.Equal(JsonValueKind.Null, row.GetProperty("person").ValueKind);
        Assert.Equal(JsonValueKind.Null, row.GetProperty("oldValue").ValueKind);
        Assert.Equal(JsonValueKind.Null, row.GetProperty("newValue").ValueKind);
        Assert.True(row.GetProperty("valuesHidden").GetBoolean());
        Assert.Empty(row.GetProperty("names").EnumerateObject());
        using var reversed = await database.Admin.GetAsync($"{History}?from=2026-02-01&to=2026-01-31", Cancel);
        Assert.Equal(HttpStatusCode.BadRequest, reversed.StatusCode);
        var problem = await reversed.Content.ReadAsStringAsync(Cancel);
        Assert.Equal("Ngày bắt đầu phải trước ngày kết thúc.", JsonDocument.Parse(problem).RootElement.GetProperty("detail").GetString());
        using var badType = await database.Admin.GetAsync($"{History}?recordType=unknown", Cancel);
        Assert.Equal(HttpStatusCode.BadRequest, badType.StatusCode);
    }

    [Fact]
    public async Task Every_source_finds_the_names_of_real_records()
    {
        RequireDatabase();
        var curriculum = await SyllabusScenario.CreateAsync(database);
        var outcome = await curriculum.AddOutcomeAsync(curriculum.Program, "PLO9");
        var teaching = await TeachingScenario.CreateAsync(database);
        var theses = await CreateAsync(database);
        var (council, thesis) = await theses.ApproveCouncilAsync();
        using var office = await EOfficeScenario.CreateAsync(database);
        var request = await office.CreateRequestAsync(EOfficeScenario.Form(submit: true));
        var today = EOfficeScenario.Date(await office.TodayAsync());
        var created = await EOfficeScenario.WriteAsync(office.Dean, EOfficeScenario.Delegations,
            new { viceDeanId = office.ViceId, startsOn = today, endsOn = today });
        Assert.Equal(HttpStatusCode.OK, created.Status);
        var delegation = (await EOfficeScenario.GetAsync(office.Dean, EOfficeScenario.Delegations)).GetProperty("items")[0].GetProperty("id").GetGuid();
        using var advising = await AdvisingScenario.CreateAsync(database);
        var note = await advising.WriteAsync();
        var lookup = database.Services.GetRequiredService<RecordNameLookup>();
        var types = database.Services.GetServices<IRecordNames>().SelectMany(source => source.RecordTypes);
        Assert.Empty(await lookup.FindAsync(types.Select(type => (type, Guid.NewGuid())), Cancel));

        (string Type, Guid Id)[] records =
        [
            ("program_outcomes", outcome), ("programs", curriculum.Program), ("majors", curriculum.Major), ("courses", curriculum.Course),
            ("teaching_plans", teaching.Plan), ("semesters", theses.Semester), ("theses", thesis), ("thesis_councils", council),
            ("faculty_rules", theses.Faculty), ("requests", request), ("delegations", delegation),
            ("student_classes", advising.ClassId), ("advising_entries", note),
        ];
        var names = await lookup.FindAsync(records, Cancel);
        Assert.Equal(records.Order(), names.Keys.Order());
        Assert.Equal(new("PLO9", curriculum.Program), names[("program_outcomes", outcome)]);
        Assert.Equal(names[("faculty_rules", theses.Faculty)].Name,
            await database.ReadAsync<string>("SELECT name FROM faculties WHERE id=@id", theses.Faculty));
        Assert.EndsWith(" · Học kỳ 1, 2026–2027", names[("teaching_plans", teaching.Plan)].Name, StringComparison.Ordinal);
        Assert.StartsWith("Đơn thử nghiệm (DT-", names[("requests", request)].Name, StringComparison.Ordinal);
        Assert.Equal(request, names[("requests", request)].OpenId);
        Assert.Equal(delegation, names[("delegations", delegation)].OpenId);
        Assert.Equal(new($"Lớp {advising.Code}", advising.ClassId), names[("student_classes", advising.ClassId)]);
        Assert.Equal(new($"Họp lớp {advising.Code}, {advising.Today:dd/MM/yyyy}", note), names[("advising_entries", note)]);
    }

    [Fact]
    public async Task An_unknown_state_or_source_is_refused()
    {
        RequireDatabase();
        using var state = await database.Admin.GetAsync($"{Notifications}?state=other", Cancel);
        Assert.Equal(HttpStatusCode.BadRequest, state.StatusCode);
        using var source = await database.Admin.GetAsync($"{History}?source=other", Cancel);
        Assert.Equal(HttpStatusCode.BadRequest, source.StatusCode);
    }

    [Fact]
    public void Every_history_record_type_has_exactly_one_registered_source()
    {
        RequireDatabase();
        var types = database.Services.GetServices<IRecordNames>().SelectMany(source => source.RecordTypes).Order(StringComparer.Ordinal);
        Assert.Equal(new[]
        {
            "assignments", "course_sections", "courses", "departments", "faculties", "faculty_rules", "lecturer_profiles",
            "lecturer_qualifications", "lecturer_workloads", "majors", "program_outcomes", "programs", "research_outputs", "semesters", "students",
            "syllabuses", "teaching_plans", "theses", "thesis_councils", "users", "requests", "delegations", "files", "sign_ins", "report_exports",
            "lab_rooms", "lab_equipment", "lab_bookings", "equipment_reports", "advising_entries", "student_classes",
            "student_projects", "conferences", "own_teaching", "school_data",
        }.Order(StringComparer.Ordinal), types);
    }

    [Fact]
    public void Every_record_type_written_in_audit_entries_and_notifications_is_known()
    {
        RequireDatabase();
        var types = database.Services.GetServices<IRecordNames>().SelectMany(source => source.RecordTypes).ToHashSet();
        var backend = new DirectoryInfo(AppContext.BaseDirectory);
        while (!File.Exists(Path.Combine(backend.FullName, "Fms.slnx"))) backend = backend.Parent!;
        var paths = new[] { "Modules", "Fms.Shared/Http" }
            .SelectMany(folder => Directory.GetFiles(Path.Combine(backend.FullName, folder), "*.cs", SearchOption.AllDirectories))
            .Where(path => !Path.GetRelativePath(backend.FullName, path).Split(Path.DirectorySeparatorChar)
                .Any(part => part is "bin" or "obj"));
        var sources = paths.ToDictionary(path => path, File.ReadAllText);
        string[] patterns =
        [
            """\bchange\.(?:Record|Notify)Async\(\s*[^,]+,\s*(?<type>"[^"]+"|[\w.]+)\s*,""",
            """\b(?:audit\.Record|notifications\.Send)Async\([^,]+,[^,]+,\s*new\(\s*(?:new\([^)]*\)|[^,]+),[^,]+,\s*(?<type>"[^"]+"|[\w.]+)\s*,""",
            """\bAccessHistory\.RecordAsync\(\s*http,\s*new\(\s*(?:new\((?:[^()]|\([^()]*\))*\)|[^,]+),[^,]+,\s*(?<type>"[^"]+")""",
            """\b(?:RecordAsync\(delivery|SavePlaceAsync\(delivery,\s*save),\s*"[^"]+",\s*(?<type>"[^"]+")""",
        ];
        var written = new HashSet<string>();
        foreach (var (path, source) in sources)
        {
            foreach (var pattern in patterns)
            {
                foreach (Match match in Regex.Matches(source, pattern))
                {
                    var expression = match.Groups["type"].Value;
                    var type = expression.StartsWith('"') ? expression.Trim('"') : ResolveTable(expression, path, sources);
                    if (type == "table") continue;
                    Assert.Contains(type, types);
                    written.Add(type);
                }
            }
        }
        // An outcome has no entry of its own. Its code explains the links of a syllabus.
        Assert.Equal(types.Except(["program_outcomes"]).Order(StringComparer.Ordinal), written.Order(StringComparer.Ordinal));
    }

    private static string ResolveTable(string expression, string path, Dictionary<string, string> sources)
    {
        var parts = expression.Split('.');
        if (parts.Length == 2) path = Path.Combine(Path.GetDirectoryName(path)!, parts[0] + ".cs");
        if (expression == "table" && Path.GetFileName(path) is "CurriculumReceiver.cs" or "FacultyReceiver.cs") return expression;

        var constant = Regex.Match(sources[path], $$"""\bconst string {{Regex.Escape(parts[^1])}}\s*=\s*"(?<type>[^"]+)\x22""");
        Assert.True(constant.Success, $"Could not resolve {expression} in {path}.");
        return constant.Groups["type"].Value;
    }

    private void RequireDatabase() => Assert.SkipUnless(database.IsAvailable, "Set FMS_TEST_DB to check notifications and history.");

    private async Task<Guid> AddNotificationAsync(Guid user, string type, Guid record, DateTime at)
    {
        await using var command = database.Source.CreateCommand("""
            INSERT INTO notifications (user_id,kind,record_type,record_id,created_at)
            VALUES (@user,'test.message',@type,@record,@at) RETURNING id
            """);
        command.Parameters.AddWithValue("user", user);
        command.Parameters.AddWithValue("type", type);
        command.Parameters.AddWithValue("record", record);
        command.Parameters.AddWithValue("at", at);
        return (Guid)(await command.ExecuteScalarAsync(Cancel))!;
    }

    private async Task<Guid> AddAuditAsync(Guid? user, string type, Guid record, DateTime at, string? value = null)
    {
        await using var command = database.Source.CreateCommand("""
            INSERT INTO audit_logs (user_id,action,record_type,record_id,old_value,new_value,ip_address,created_at)
            VALUES (@user,'test.changed',@type,@record,@value,@value,'192.0.2.1',@at) RETURNING id
            """);
        command.Parameters.AddWithValue("user", NpgsqlDbType.Uuid, (object?)user ?? DBNull.Value);
        command.Parameters.AddWithValue("type", type);
        command.Parameters.AddWithValue("record", record);
        command.Parameters.AddWithValue("at", at);
        command.Parameters.AddWithValue("value", NpgsqlDbType.Jsonb, (object?)value ?? DBNull.Value);
        return (Guid)(await command.ExecuteScalarAsync(Cancel))!;
    }
}
