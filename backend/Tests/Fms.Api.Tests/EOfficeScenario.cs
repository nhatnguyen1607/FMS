using System.Globalization;
using System.Net;
using System.Text.Json;
using Fms.Shared.Infrastructure;

namespace Fms.Api.Tests;

internal sealed class EOfficeScenario(DatabaseFixture database) : IDisposable
{
    internal const string Requests = "/api/v1/requests";
    internal const string Delegations = "/api/v1/delegations";
    internal const HttpStatusCode Done = HttpStatusCode.NoContent;
    private readonly List<HttpClient> browsers = [];

    internal Guid Faculty { get; private set; }
    internal Guid Department { get; private set; }
    internal Guid OtherDepartment { get; private set; }
    internal Guid AuthorId { get; private set; }
    internal Guid HeadId { get; private set; }
    internal Guid DeanId { get; private set; }
    internal Guid ViceId { get; private set; }
    internal HttpClient Author { get; private set; } = null!;
    internal HttpClient Head { get; private set; } = null!;
    internal HttpClient OtherHead { get; private set; } = null!;
    internal HttpClient Dean { get; private set; } = null!;
    internal HttpClient Vice { get; private set; } = null!;
    internal HttpClient Secretary { get; private set; } = null!;
    internal HttpClient ForeignDean { get; private set; } = null!;
    internal HttpClient Admin => database.Admin;
    internal static CancellationToken Cancel => TestContext.Current.CancellationToken;

    internal static async Task<EOfficeScenario> CreateAsync(DatabaseFixture database, bool approvers = true)
    {
        Assert.SkipUnless(database.IsAvailable, "Set FMS_TEST_DB to run the E-Office tests.");
        var scenario = new EOfficeScenario(database);
        scenario.Faculty = await database.CreateFacultyAsync();
        scenario.Department = await database.CreateDepartmentAsync(scenario.Faculty);
        scenario.OtherDepartment = await database.CreateDepartmentAsync(scenario.Faculty);
        (scenario.AuthorId, scenario.Author) = await scenario.AddPersonAsync("Lecturer", membership: scenario.Department);
        if (approvers)
        {
            (scenario.HeadId, scenario.Head) = await scenario.AddPersonAsync("DepartmentHead", scenario.Department,
                membership: scenario.Department);
            (scenario.DeanId, scenario.Dean) = await scenario.AddPersonAsync("Dean");
        }
        (_, scenario.OtherHead) = await scenario.AddPersonAsync("DepartmentHead", scenario.OtherDepartment);
        (scenario.ViceId, scenario.Vice) = await scenario.AddPersonAsync("ViceDean", portfolio: "training");
        (_, scenario.Secretary) = await scenario.AddPersonAsync("Secretary");
        (_, scenario.ForeignDean) = await scenario.AddPersonAsync("Dean", faculty: database.OtherFaculty);
        return scenario;
    }

    internal async Task<(Guid Id, HttpClient Browser)> AddPersonAsync(string role, Guid? department = null, string? portfolio = null,
        Guid? membership = null, Guid? faculty = null)
    {
        var id = await database.CreateAccountAsync($"eoffice-{Guid.NewGuid():N}", role, faculty ?? Faculty, department, portfolio, membership);
        var browser = database.SignIn(id);
        browsers.Add(browser);
        return (id, browser);
    }

    internal static Dictionary<string, string> Form(string kind = "LEAVE", bool submit = false, string title = "Đơn thử nghiệm") => new()
    {
        ["kind"] = kind, ["title"] = title, ["content"] = "Nội dung của đơn", ["submit"] = submit ? "true" : "false",
        ["startsOn"] = "2026-12-20", ["endsOn"] = "2026-12-21",
    };

    internal async Task<Guid> CreateRequestAsync(Dictionary<string, string>? fields = null, HttpClient? browser = null, byte[]? pdf = null)
    {
        var (status, body) = await SendAsync(browser ?? Author, HttpMethod.Post, Requests, fields ?? Form(), pdf);
        Assert.Equal(HttpStatusCode.OK, status);
        return body!.Value.GetProperty("id").GetGuid();
    }

    internal static Task<(HttpStatusCode Status, JsonElement? Body)> SendAsync(HttpClient browser, HttpMethod method, string path,
        Dictionary<string, string> fields, byte[]? pdf = null, bool includeHeader = true) =>
        ResearchScenario.SendAsync(browser, method, path, fields, pdf, includeHeader);

    internal Task<JsonElement> ReadAsync(Guid id, HttpClient? browser = null) => GetAsync(browser ?? Author, $"{Requests}/{id}");

    internal async Task<string> VersionAsync(Guid id, HttpClient? browser = null) => (await ReadAsync(id, browser)).GetProperty("version").GetString()!;

    internal async Task<(HttpStatusCode Status, string? Detail)> MoveAsync(HttpClient browser, Guid id, string action, string? reason = null,
        string? version = null) => await WriteAsync(browser, $"{Requests}/{id}/{action}", new { version = version ?? await VersionAsync(id), reason });

    internal static Task<(HttpStatusCode Status, string? Detail)> WriteAsync(HttpClient browser, string path, object? body = null,
        bool includeHeader = true) => LecturerScenario.WriteAsync(browser, HttpMethod.Post, path, body, includeHeader);

    internal async Task<Guid> AddStudentAsync(Guid? faculty = null)
    {
        await using var command = database.Source.CreateCommand("""
            INSERT INTO students (faculty_id,student_code,full_name) VALUES (@faculty,@code,'Sinh viên thực tập') RETURNING id
            """);
        command.Parameters.AddWithValue("faculty", faculty ?? Faculty);
        command.Parameters.AddWithValue("code", Guid.NewGuid().ToString("N"));
        return (Guid)(await command.ExecuteScalarAsync(Cancel))!;
    }

    /// <summary>The school gives a class code only once in a semester, so every test has its own.</summary>
    internal string Class(string name) => $"{name}-{Department.ToString("N")[..12]}";

    /// <summary>Rooms are checked in the whole school, so every test has its own.</summary>
    internal string Room(string name) => $"{name}-{Department.ToString("N")[..12]}";

    internal Task<DateOnly> TodayAsync() => database.ReadAsync<DateOnly>($"SELECT {VietnamDate.Today} WHERE @id IS NOT NULL", Faculty);
    internal static string Date(DateOnly value) => value.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
    internal static Task<JsonElement> GetAsync(HttpClient browser, string path) => ResearchScenario.GetAsync(browser, path);
    internal static Task<HttpStatusCode> StatusAsync(HttpClient browser, string path) => ResearchScenario.StatusAsync(browser, path);

    public void Dispose()
    {
        foreach (var browser in browsers) browser.Dispose();
    }
}
