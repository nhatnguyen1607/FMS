using System.Net;
using System.Text.Json;
using Fms.Shared.Infrastructure;

namespace Fms.Api.Tests;

internal sealed class AdvisingScenario(DatabaseFixture database) : IDisposable
{
    internal const string BasePath = "/api/v1/advising";
    internal const string Entries = BasePath + "/entries";
    internal static CancellationToken Cancel => TestContext.Current.CancellationToken;

    private readonly List<HttpClient> browsers = [];
    internal Guid Faculty { get; private set; }
    internal Guid Department { get; private set; }
    internal HttpClient Dean { get; private set; } = null!;
    internal HttpClient Secretary { get; private set; } = null!;
    internal HttpClient Vice { get; private set; } = null!;
    internal HttpClient Head { get; private set; } = null!;
    internal Guid ClassId { get; private set; }
    internal Guid EmptyClass { get; private set; }
    internal Guid StudentId { get; private set; }
    internal Guid AdviserId { get; private set; }
    internal string Code { get; } = $"CV-{Guid.NewGuid():N}"[..19];
    internal DateOnly Today { get; private set; }
    internal HttpClient Lecturer { get; private set; } = null!;
    internal HttpClient Past { get; private set; } = null!;
    internal HttpClient Future { get; private set; } = null!;

    internal static async Task<AdvisingScenario> CreateAsync(DatabaseFixture database)
    {
        Assert.SkipUnless(database.IsAvailable, "Set FMS_TEST_DB to run the advising tests.");
        var scenario = new AdvisingScenario(database);
        scenario.Faculty = await database.CreateFacultyAsync();
        scenario.Department = await database.CreateDepartmentAsync(scenario.Faculty);
        (_, scenario.Dean) = await scenario.PersonAsync("Dean");
        (_, scenario.Secretary) = await scenario.PersonAsync("Secretary");
        (_, scenario.Vice) = await scenario.PersonAsync("ViceDean", portfolio: "training");
        (_, scenario.Head) = await scenario.PersonAsync("DepartmentHead");
        (var past, scenario.Past) = await scenario.PersonAsync("Lecturer");
        (scenario.AdviserId, scenario.Lecturer) = await scenario.PersonAsync("Lecturer");
        (var future, scenario.Future) = await scenario.PersonAsync("Lecturer");
        scenario.Today = await scenario.SqlAsync<DateOnly>($"SELECT {VietnamDate.Today}");
        scenario.ClassId = await scenario.AddClassAsync(scenario.Code);
        scenario.EmptyClass = await scenario.AddClassAsync(scenario.Code + "-Z");
        scenario.StudentId = await scenario.AddStudentAsync("01");
        await scenario.SqlAsync<int>($"""
            INSERT INTO class_advisers (class_id, lecturer_id, starts_on, ends_on) VALUES
            (@class, @past, {VietnamDate.Today}-30, {VietnamDate.Today}-2),
            (@class, @current, {VietnamDate.Today}-1, {VietnamDate.Today}),
            (@class, @future, {VietnamDate.Today}+1, NULL);
            SELECT 1
            """, ("class", scenario.ClassId), ("past", past), ("current", scenario.AdviserId), ("future", future));
        return scenario;
    }

    internal async Task<(Guid Id, HttpClient Browser)> PersonAsync(string role, Guid? faculty = null,
        Guid? department = null, string? portfolio = null)
    {
        var id = await database.CreateAccountAsync($"CV-{Guid.NewGuid():N}", role, faculty ?? Faculty,
            role == "DepartmentHead" ? department ?? Department : null, portfolio, role == "Lecturer" ? department ?? Department : null);
        var browser = database.SignIn(id);
        browsers.Add(browser);
        return (id, browser);
    }

    private Task<Guid> AddClassAsync(string code) => SqlAsync<Guid>("""
        INSERT INTO student_classes (faculty_id, code, cohort) VALUES (@faculty, @code, 2026) RETURNING id
        """, ("faculty", Faculty), ("code", code));

    internal Task<Guid> AddCourseAsync(string? code = null) => SqlAsync<Guid>("""
        INSERT INTO courses (department_id, code, name, credits) VALUES (@department,@code,'Phổ điểm',3) RETURNING id
        """, ("department", Department), ("code", code ?? Code));

    internal Task<int> AddResultAsync(Guid term, Guid course, Guid student, string section, decimal score, bool passed) =>
        SqlAsync<int>("""
            INSERT INTO course_results (semester_id, student_id, course_id, class_code, score, passed)
            VALUES (@term,@student,@course,@section,@score,@passed); SELECT 1
            """, ("term", term), ("student", student), ("course", course), ("section", section), ("score", score), ("passed", passed));

    internal Task<Guid> AddStudentAsync(string suffix) => SqlAsync<Guid>("""
        INSERT INTO students (faculty_id, class_id, student_code, full_name) VALUES (@faculty, @class, @code, @code) RETURNING id
        """, ("faculty", Faculty), ("class", ClassId), ("code", Code[..15] + suffix));

    internal Task<Guid> AddSemesterAsync(string code) => SqlAsync<Guid>($"""
        INSERT INTO semesters (code, academic_year, starts_on, ends_on)
        VALUES (@code, left(@code,4)::smallint, {VietnamDate.Today}-20, {VietnamDate.Today}-5) RETURNING id
        """, ("code", code));

    internal async Task<T> SqlAsync<T>(string sql, params (string Name, object Value)[] values)
    {
        await using var command = database.Source.CreateCommand(sql);
        foreach (var (name, value) in values) command.Parameters.AddWithValue(name, value);
        return (T)(await command.ExecuteScalarAsync(Cancel))!;
    }

    internal Dictionary<string, string> Form(string kind = "CLASS_MEETING", DateOnly? day = null, string content = "Ghi nhận",
        Guid? student = null) => new()
        {
            ["classId"] = ClassId.ToString(), ["kind"] = kind, ["heldOn"] = EOfficeScenario.Date(day ?? Today),
            ["content"] = content, ["studentId"] = student?.ToString() ?? ""
        };

    internal async Task<Guid> WriteAsync(Dictionary<string, string>? form = null, byte[]? pdf = null)
    {
        var (status, body) = await EOfficeScenario.SendAsync(Lecturer, HttpMethod.Post, Entries, form ?? Form(), pdf);
        Assert.Equal(HttpStatusCode.OK, status);
        return body!.Value.GetProperty("id").GetGuid();
    }

    internal static Task<JsonElement> GetAsync(HttpClient browser, string path) => EOfficeScenario.GetAsync(browser, path);
    internal static Task<HttpStatusCode> StatusAsync(HttpClient browser, string path) => EOfficeScenario.StatusAsync(browser, path);

    public void Dispose()
    {
        foreach (var browser in browsers) browser.Dispose();
    }
}
