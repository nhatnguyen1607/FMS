using System.Net;
using System.Text.Json;

namespace Fms.Api.Tests;

/// <summary>A faculty of its own with two departments, a programme with three outcomes and a course that one lecturer teaches.</summary>
internal sealed class SyllabusScenario
{
    internal const string SyllabusesPath = "/api/v1/syllabuses";
    internal static readonly (HttpStatusCode, string?) Done = (HttpStatusCode.NoContent, null);
    private static CancellationToken Cancel => TestContext.Current.CancellationToken;
    private readonly DatabaseFixture database;
    private readonly string tag = Guid.NewGuid().ToString("N")[..8];
    private int count;

    private SyllabusScenario(DatabaseFixture database) => this.database = database;

    internal Guid Faculty { get; private set; }
    internal Guid Department { get; private set; }
    internal Guid OtherDepartment { get; private set; }
    internal Guid Major { get; private set; }
    internal Guid Program { get; private set; }
    internal Guid Course { get; private set; }
    internal Guid[] Outcomes { get; private set; } = [];
    internal Guid LecturerId { get; private set; }
    internal Guid? TrainingViceDeanId { get; private set; }
    internal HttpClient Lecturer { get; private set; } = null!;
    internal HttpClient OtherLecturer { get; private set; } = null!;
    internal HttpClient Head { get; private set; } = null!;
    internal HttpClient OtherHead { get; private set; } = null!;
    internal HttpClient ViceDean { get; private set; } = null!;
    internal HttpClient ResearchViceDean { get; private set; } = null!;
    internal HttpClient Dean { get; private set; } = null!;
    internal HttpClient Secretary { get; private set; } = null!;

    internal static async Task<SyllabusScenario> CreateAsync(DatabaseFixture database, bool withViceDean = true)
    {
        Assert.SkipUnless(database.IsAvailable, "Set FMS_TEST_DB to run the syllabus tests.");
        var scenario = new SyllabusScenario(database);
        await scenario.FillAsync(withViceDean);
        return scenario;
    }

    private async Task FillAsync(bool withViceDean)
    {
        Faculty = await database.CreateFacultyAsync();
        Department = await database.CreateDepartmentAsync(Faculty);
        OtherDepartment = await database.CreateDepartmentAsync(Faculty);
        Major = await InsertAsync("INSERT INTO majors (faculty_id,code,name) VALUES (@a,@text,@text) RETURNING id", Faculty, null, $"M{tag}");
        Course = await AddCourseAsync(Department);
        Program = await AddProgramAsync(2024, Course);
        Outcomes = [await AddOutcomeAsync(Program, "PLO1"), await AddOutcomeAsync(Program, "PLO2"), await AddOutcomeAsync(Program, "PLO3")];
        (LecturerId, Lecturer) = await AddPersonAsync("Lecturer", membership: Department);
        (_, OtherLecturer) = await AddPersonAsync("Lecturer", membership: Department);
        (_, Head) = await AddPersonAsync("DepartmentHead", Department);
        (_, OtherHead) = await AddPersonAsync("DepartmentHead", OtherDepartment);
        (_, Dean) = await AddPersonAsync("Dean");
        (_, Secretary) = await AddPersonAsync("Secretary");
        (_, ResearchViceDean) = await AddPersonAsync("ViceDean", portfolio: "research");
        if (withViceDean) (TrainingViceDeanId, ViceDean) = await AddPersonAsync("ViceDean", portfolio: "training");
        await TeachAsync(Course, Department, LecturerId, "DEAN_APPROVED");
    }

    internal async Task<(Guid Id, HttpClient Browser)> AddPersonAsync(string role, Guid? department = null, string? portfolio = null, Guid? membership = null)
    {
        var id = await database.CreateAccountAsync($"{tag}-{role}-{++count}", role, Faculty, department, portfolio, membership);
        return (id, database.SignIn(id));
    }

    internal Task<Guid> AddCourseAsync(Guid department) => InsertAsync(
        "INSERT INTO courses (department_id,code,name,credits) VALUES (@a,@text,'Học phần',3) RETURNING id", department, null, $"C{tag}{++count}");

    internal async Task<Guid> AddProgramAsync(int firstCohort, Guid course)
    {
        var program = await InsertAsync($"INSERT INTO programs (major_id,code,name,first_cohort) VALUES (@a,@text,'Chương trình',{firstCohort}) RETURNING id",
            Major, null, $"P{tag}{++count}");
        await InsertAsync("INSERT INTO program_courses (program_id,course_id,knowledge_block) VALUES (@a,@b,'Cơ sở ngành') RETURNING program_id", program, course);
        return program;
    }

    internal Task<Guid> AddOutcomeAsync(Guid program, string code) =>
        InsertAsync("INSERT INTO program_outcomes (program_id,code,content) VALUES (@a,@text,'Nội dung') RETURNING id", program, null, code);

    /// <summary>What the receiver does with an outcome that the school changed or took back.</summary>
    internal Task RetireAsync(Guid outcome) => RunAsync("UPDATE program_outcomes SET retired_at=now() WHERE id=@id", outcome);

    /// <summary>Every call needs another department, because a department has one plan in a semester.</summary>
    internal async Task TeachAsync(Guid course, Guid department, Guid lecturer, string planStatus)
    {
        var plan = await InsertAsync($"""
            INSERT INTO teaching_plans (department_id,semester_id,status,reviewed_by,reviewed_at)
            SELECT @a,id,'{planStatus}',{(planStatus == "DEAN_APPROVED" ? "@b,now()" : "NULL,NULL")} FROM semesters WHERE code='20261' RETURNING id
            """, department, lecturer);
        var section = await InsertAsync("""
            INSERT INTO course_sections (plan_id,course_id,class_code,student_count) VALUES (@a,@b,@text,40) RETURNING id
            """, plan, course, $"L{tag}{++count}");
        await InsertAsync("INSERT INTO teaching_assignments (section_id,lecturer_id) VALUES (@a,@b) RETURNING section_id", section, lecturer);
    }

    internal Task RemoveViceDeanAsync() => RunAsync("DELETE FROM assignments WHERE user_id=@id", TrainingViceDeanId!.Value);

    internal static object Clo(string code, params Guid[] links) => new { code, content = $"Nội dung {code}", links };

    internal static async Task<(HttpStatusCode Status, JsonElement? Body)> SaveAsync(HttpClient browser, HttpMethod method, string path, object[] outcomes,
        string note = "", string? version = null, byte[]? file = null, bool includeHeader = true)
    {
        var fields = new Dictionary<string, string> { ["changeNote"] = note, ["outcomes"] = JsonSerializer.Serialize(outcomes), ["version"] = version ?? "" };
        return await ResearchScenario.SendAsync(browser, method, path, fields, file, includeHeader);
    }

    internal static Task<(HttpStatusCode Status, JsonElement? Body)> CreateAsync(HttpClient browser, Guid course, object[] outcomes, string note = "") =>
        SaveAsync(browser, HttpMethod.Post, $"{SyllabusesPath}/courses/{course}", outcomes, note, file: ThesisScenario.Pdf());

    internal async Task<Guid> CreateDraftAsync(HttpClient? browser = null, string note = "")
    {
        var (status, body) = await CreateAsync(browser ?? Lecturer, Course, [Clo("CLO1", Outcomes[0], Outcomes[1]), Clo("CLO2")], note);
        Assert.Equal(HttpStatusCode.OK, status);
        return body!.Value.GetProperty("id").GetGuid();
    }

    internal async Task<(HttpStatusCode Status, JsonElement? Body)> EditAsync(HttpClient browser, Guid id, object[] outcomes, string? version = null, string note = "") =>
        await SaveAsync(browser, HttpMethod.Put, $"{SyllabusesPath}/{id}", outcomes, note, version ?? await ReadVersionAsync(id));

    internal async Task<(HttpStatusCode Status, string? Detail)> StepAsync(HttpClient browser, Guid id, string step, string? reason = null, string? version = null) =>
        await LecturerScenario.WriteAsync(browser, HttpMethod.Post, $"{SyllabusesPath}/{id}/{step}", new { reason, version = version ?? await ReadVersionAsync(id) }, true);

    internal async Task<Guid> ApproveNewAsync(string note = "")
    {
        var id = await CreateDraftAsync(note: note);
        Assert.Equal(Done, await StepAsync(Lecturer, id, "submit"));
        foreach (var reviewer in new[] { Head, ViceDean, Dean }) Assert.Equal(Done, await StepAsync(reviewer, id, "approve"));
        return id;
    }

    internal Task<JsonElement> ReadCourseAsync(HttpClient? browser = null) =>
        ResearchScenario.GetAsync(browser ?? database.Admin, $"{SyllabusesPath}/courses/{Course}");

    internal async Task<JsonElement> ReadAsync(Guid id, HttpClient? browser = null) =>
        (await ReadCourseAsync(browser)).GetProperty("versions").EnumerateArray().Single(version => version.GetProperty("id").GetGuid() == id);

    internal async Task<string> ReadVersionAsync(Guid id) => (await ReadAsync(id)).GetProperty("version").GetString()!;

    internal async Task<string> ReadStatusAsync(Guid id) => (await ReadAsync(id)).GetProperty("status").GetString()!;

    private async Task<Guid> InsertAsync(string sql, Guid a, Guid? b = null, string? text = null)
    {
        await using var command = database.Source.CreateCommand(sql);
        command.Parameters.AddWithValue("a", a);
        Shared.Infrastructure.Sql.AddId(command, "b", b);
        Shared.Infrastructure.Sql.AddText(command, "text", text);
        return (Guid)(await command.ExecuteScalarAsync(Cancel))!;
    }

    private async Task RunAsync(string sql, Guid id)
    {
        await using var command = database.Source.CreateCommand(sql);
        command.Parameters.AddWithValue("id", id);
        await command.ExecuteNonQueryAsync(Cancel);
    }
}
