using System.Net;
using System.Text.Json;
using NpgsqlTypes;

namespace Fms.Api.Tests;

/// <summary>A faculty of its own with finished work in 2020, a year that is over. Every number is a test value only.</summary>
internal sealed class WorkloadScenario
{
    internal const string RulesPath = "/api/v1/faculty-rules";
    internal const string WorkloadsPath = "/api/v1/workloads";
    internal const string OwnPath = "/api/v1/my-workload";
    internal const short Year = 2020;
    internal static readonly (HttpStatusCode, string?) Done = (HttpStatusCode.NoContent, null);
    private static CancellationToken Cancel => TestContext.Current.CancellationToken;
    private readonly DatabaseFixture database;
    private readonly string tag = Guid.NewGuid().ToString("N")[..8];
    private readonly List<Guid> people = [];
    private int count;

    private WorkloadScenario(DatabaseFixture database) => this.database = database;

    internal Guid Faculty { get; private set; }
    internal Guid Department { get; private set; }
    internal Guid Semester { get; private set; }
    internal Guid LecturerId { get; private set; }
    internal HttpClient Lecturer { get; private set; } = null!;
    internal HttpClient Head { get; private set; } = null!;
    internal HttpClient Dean { get; private set; } = null!;
    internal HttpClient ViceDean { get; private set; } = null!;
    internal HttpClient Secretary { get; private set; } = null!;

    internal static async Task<WorkloadScenario> CreateAsync(DatabaseFixture database)
    {
        Assert.SkipUnless(database.IsAvailable, "Set FMS_TEST_DB to run the workload tests.");
        var scenario = new WorkloadScenario(database);
        await scenario.FillAsync();
        return scenario;
    }

    private async Task FillAsync()
    {
        await RunAsync("INSERT INTO semesters (code,academic_year,starts_on,ends_on) VALUES ('20201',2020,'2020-08-17','2021-01-17'),('20202',2020,'2021-01-25','2021-06-20') ON CONFLICT DO NOTHING");
        Semester = await ReadAsync<Guid>("SELECT id FROM semesters WHERE code='20201'");
        Faculty = await database.CreateFacultyAsync();
        Department = await database.CreateDepartmentAsync(Faculty);
        (LecturerId, Lecturer) = await AddPersonAsync("Lecturer", membership: Department);
        (_, Head) = await AddPersonAsync("DepartmentHead", Department);
        (_, Dean) = await AddPersonAsync("Dean");
        (_, ViceDean) = await AddPersonAsync("ViceDean", portfolio: "training");
        (_, Secretary) = await AddPersonAsync("Secretary");
    }

    internal async Task<(Guid Id, HttpClient Browser)> AddPersonAsync(string role, Guid? department = null, string? portfolio = null, Guid? membership = null)
    {
        var id = await database.CreateAccountAsync($"{tag}-{role}-{++count}", role, Faculty, department, portfolio, membership);
        if (role != "Secretary") people.Add(id);
        return (id, database.SignIn(id));
    }

    internal static object Rule(string code, decimal? value, decimal? min = null) => new { code, value, min };

    /// <summary>A class of 3 credits is worth 45 hours, a thesis 20, and an article 100 with 60% for the lead author.</summary>
    internal static object[] AllRules(decimal hoursPerCredit = 15, decimal passMark = 5) =>
    [
        Rule("HOURS_PER_CREDIT", hoursPerCredit), Rule("K_SIZE", 1, 0), Rule("K_SIZE", 1.2m, 61), Rule("K_LANG_VI", 1), Rule("THESIS_HOURS", 20),
        Rule("THESIS_WEIGHT_SUPERVISOR", 30), Rule("THESIS_WEIGHT_REVIEWER", 30), Rule("THESIS_WEIGHT_COUNCIL", 40), Rule("PASS_MARK", passMark),
        Rule("RESEARCH_HOURS_SCOPUS", 100), Rule("LEAD_AUTHOR_SHARE", 60),
    ];

    internal static async Task<string?> ReadVersionAsync(HttpClient browser, short year = Year) =>
        (await ReadRulesAsync(browser, year)).GetProperty("version").GetString();

    internal static Task<JsonElement> ReadRulesAsync(HttpClient browser, short year = Year) =>
        ThesisScenario.GetAsync(browser, $"{RulesPath}?academicYear={year}");

    internal static async Task<(HttpStatusCode Status, string? Detail)> SaveRulesAsync(HttpClient browser, object[] rules, short year = Year) =>
        await ThesisScenario.WriteAsync(browser, HttpMethod.Put, RulesPath, new { academicYear = year, version = await ReadVersionAsync(browser, year), rules });

    internal static async Task<(HttpStatusCode Status, string? Detail)> ApproveRulesAsync(HttpClient browser, short year = Year) =>
        await ThesisScenario.WriteAsync(browser, HttpMethod.Post, $"{RulesPath}/approve", new { academicYear = year, version = await ReadVersionAsync(browser, year) });

    internal async Task DecideRulesAsync(params object[] rules)
    {
        Assert.Equal(Done, await SaveRulesAsync(Secretary, rules.Length > 0 ? rules : AllRules()));
        Assert.Equal(Done, await ApproveRulesAsync(Dean));
    }

    internal Task<(HttpStatusCode Status, string? Detail)> CloseAsync(HttpClient? browser = null, short year = Year) =>
        ThesisScenario.WriteAsync(browser ?? Dean, HttpMethod.Post, $"{WorkloadsPath}/close", new { academicYear = year });

    internal Task SetQuotaAsync(Guid person, decimal teaching = 60, decimal reduction = 10, short year = Year) => RunAsync($"""
        INSERT INTO lecturer_workloads (user_id,academic_year,teaching_quota,research_quota,reduction_hours)
        VALUES ('{person}',{year},{teaching.ToString(System.Globalization.CultureInfo.InvariantCulture)},50,{reduction.ToString(System.Globalization.CultureInfo.InvariantCulture)})
        """);

    internal async Task SetEveryQuotaAsync(short year = Year)
    {
        foreach (var person in people) await SetQuotaAsync(person, year: year);
    }

    internal async Task<(Guid Plan, Guid Section)> AddClassAsync(string status = "DEAN_APPROVED", int students = 50)
    {
        var course = await ReadAsync<Guid>($"INSERT INTO courses (department_id,code,name,credits) VALUES ('{Department}','{tag}{++count}','Môn',3) RETURNING id");
        var plan = await ReadAsync<Guid>($"""
            INSERT INTO teaching_plans (department_id,semester_id,status,reviewed_by,reviewed_at)
            VALUES ('{Department}','{Semester}','{status}',{(status == "DEAN_APPROVED" ? $"'{LecturerId}',now()" : "NULL,NULL")})
            ON CONFLICT (department_id,semester_id) DO UPDATE SET status=EXCLUDED.status RETURNING id
            """);
        var section = await ReadAsync<Guid>($"""
            INSERT INTO course_sections (plan_id,course_id,class_code,student_count,language,class_type)
            VALUES ('{plan}','{course}','{tag}-{++count}',{students},'VI','STANDARD') RETURNING id
            """);
        await RunAsync($"INSERT INTO teaching_assignments (section_id,lecturer_id) VALUES ('{section}','{LecturerId}')");
        return (plan, section);
    }

    internal async Task<Guid> AddThesisAsync(decimal? score = 8, string status = "IN_PROGRESS")
    {
        var student = await ReadAsync<Guid>($"INSERT INTO students (faculty_id,student_code,full_name) VALUES ('{Faculty}','{tag}{++count}','Sinh viên') RETURNING id");
        await using var command = database.Source.CreateCommand($"""
            INSERT INTO theses (student_id,semester_id,department_id,supervisor_id,title_vi,title_en,supervisor_score,reviewer_score,council_score,status)
            VALUES ('{student}','{Semester}','{Department}','{LecturerId}','Đề tài','Topic',@score,@score,@score,'{status}') RETURNING id
            """);
        command.Parameters.AddWithValue("score", NpgsqlDbType.Numeric, (object?)score ?? DBNull.Value);
        return (Guid)(await command.ExecuteScalarAsync(Cancel))!;
    }

    /// <summary>An article of three authors with the lecturer as the lead.</summary>
    internal async Task<Guid> AddOutputAsync(bool approved = true)
    {
        var file = await ReadAsync<Guid>($"""
            INSERT INTO files (id,file_name,content_type,size_bytes,storage_key,uploaded_by)
            VALUES (gen_random_uuid(),'a.pdf','application/pdf',1,gen_random_uuid()::text,'{LecturerId}') RETURNING id
            """);
        var review = approved ? $"'VERIFIED','{LecturerId}',now(),'{LecturerId}',now()" : "'PENDING',NULL,NULL,NULL,NULL";
        var output = await ReadAsync<Guid>($"""
            INSERT INTO research_outputs (declared_by,academic_year,category,title,total_authors,evidence_file_id,status,verified_by,verified_at,approved_by,approved_at)
            VALUES ('{LecturerId}',{Year},'SCOPUS','{tag} {++count}',3,'{file}',{review}) RETURNING id
            """);
        await RunAsync($"INSERT INTO research_authors (output_id,lecturer_id,author_role,confirmed_at) VALUES ('{output}','{LecturerId}','FIRST_CORR',now())");
        return output;
    }

    /// <summary>One class, one defended thesis and one article, with every quota and number: ready to be closed.</summary>
    internal async Task FinishYearAsync()
    {
        await AddClassAsync();
        await AddThesisAsync();
        await AddOutputAsync();
        await SetEveryQuotaAsync();
        await DecideRulesAsync();
    }

    internal static Task<JsonElement> ReadOwnAsync(HttpClient browser, short year = Year) =>
        ThesisScenario.GetAsync(browser, $"{OwnPath}?academicYear={year}");

    internal static Task<JsonElement> ReadListAsync(HttpClient browser, string filters = "", short year = Year) =>
        ThesisScenario.GetAsync(browser, $"{WorkloadsPath}?academicYear={year}{filters}");

    internal async Task<T> ReadAsync<T>(string sql)
    {
        await using var command = database.Source.CreateCommand(sql);
        return (T)(await command.ExecuteScalarAsync(Cancel))!;
    }

    internal async Task RunAsync(string sql)
    {
        await using var command = database.Source.CreateCommand(sql);
        await command.ExecuteNonQueryAsync(Cancel);
    }
}
