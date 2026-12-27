using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using NpgsqlTypes;

namespace Fms.Api.Tests;

/// <summary>A faculty of its own with two departments, so parallel tests never see each other's outputs.</summary>
internal sealed class ResearchScenario
{
    internal const string OutputsPath = "/api/v1/research-outputs";
    internal const string Lead = "FIRST_CORR";
    internal const string CoAuthor = "CO_AUTHOR";
    internal static readonly (HttpStatusCode, string?) Done = (HttpStatusCode.NoContent, null);
    private static CancellationToken Cancel => TestContext.Current.CancellationToken;
    private readonly DatabaseFixture database;
    private readonly string tag = Guid.NewGuid().ToString("N")[..8];
    private int count;

    private ResearchScenario(DatabaseFixture database) => this.database = database;

    internal Guid Faculty { get; private set; }
    internal Guid Department { get; private set; }
    internal Guid OtherDepartment { get; private set; }
    internal Guid AuthorId { get; private set; }
    internal HttpClient Author { get; private set; } = null!;
    internal HttpClient Colleague { get; private set; } = null!;
    internal HttpClient Head { get; private set; } = null!;
    internal HttpClient OtherHead { get; private set; } = null!;
    internal HttpClient Dean { get; private set; } = null!;
    internal HttpClient ResearchViceDean { get; private set; } = null!;
    internal HttpClient TrainingViceDean { get; private set; } = null!;
    internal HttpClient Secretary { get; private set; } = null!;

    internal static async Task<ResearchScenario> CreateAsync(DatabaseFixture database)
    {
        Assert.SkipUnless(database.IsAvailable, "Set FMS_TEST_DB to run the research tests.");
        var scenario = new ResearchScenario(database);
        scenario.Faculty = await database.CreateFacultyAsync();
        scenario.Department = await database.CreateDepartmentAsync(scenario.Faculty);
        scenario.OtherDepartment = await database.CreateDepartmentAsync(scenario.Faculty);
        (scenario.AuthorId, scenario.Author) = await scenario.AddPersonAsync("Lecturer", membership: scenario.Department);
        (_, scenario.Colleague) = await scenario.AddPersonAsync("Lecturer", membership: scenario.OtherDepartment);
        (_, scenario.Head) = await scenario.AddPersonAsync("DepartmentHead", scenario.Department);
        (_, scenario.OtherHead) = await scenario.AddPersonAsync("DepartmentHead", scenario.OtherDepartment);
        (_, scenario.Dean) = await scenario.AddPersonAsync("Dean");
        (_, scenario.ResearchViceDean) = await scenario.AddPersonAsync("ViceDean", portfolio: "research");
        (_, scenario.TrainingViceDean) = await scenario.AddPersonAsync("ViceDean", portfolio: "training");
        (_, scenario.Secretary) = await scenario.AddPersonAsync("Secretary");
        return scenario;
    }

    internal async Task<(Guid Id, HttpClient Browser)> AddPersonAsync(string role, Guid? department = null, string? portfolio = null,
        Guid? membership = null, Guid? faculty = null)
    {
        var id = await database.CreateAccountAsync($"{tag}-{role}-{++count}", role, faculty ?? Faculty, department, portfolio, membership);
        return (id, database.SignIn(id));
    }

    /// <summary>A test value only. The school has not decided any number.</summary>
    internal async Task SetCoefficientAsync(string code, decimal value, bool approved = true)
    {
        await using var command = database.Source.CreateCommand("""
            INSERT INTO faculty_rules (faculty_id, academic_year, kind, code, value, approved_by, approved_at)
            VALUES (@faculty, 2026, 'COEFFICIENT', @code, @value, @by, CASE WHEN @by IS NULL THEN NULL ELSE now() END)
            """);
        command.Parameters.AddWithValue("faculty", Faculty);
        command.Parameters.AddWithValue("code", code);
        command.Parameters.AddWithValue("value", value);
        command.Parameters.AddWithValue("by", NpgsqlDbType.Uuid, approved ? AuthorId : DBNull.Value);
        await command.ExecuteNonQueryAsync(Cancel);
    }

    internal string NewTitle() => $"Công trình {tag} {++count}";

    internal static Dictionary<string, string> Declaration(string title, string role = Lead, int totalAuthors = 3, string? doi = null,
        string category = "SCOPUS", string year = "2026") => new()
        {
            ["academicYear"] = year, ["category"] = category, ["title"] = title, ["doiOrCode"] = doi ?? "", ["role"] = role,
            ["totalAuthors"] = $"{totalAuthors}",
        };

    internal static async Task<(HttpStatusCode Status, JsonElement? Body)> SendAsync(HttpClient browser, HttpMethod method, string path,
        Dictionary<string, string> fields, byte[]? evidence, bool includeHeader = true)
    {
        using var form = new MultipartFormDataContent();
        foreach (var (name, value) in fields) form.Add(new StringContent(value), name);
        if (evidence is not null) form.Add(new ByteArrayContent(evidence), "file", "Minh chứng.pdf");
        using var request = new HttpRequestMessage(method, path) { Content = form };
        if (includeHeader) request.Headers.Add("X-FMS-Request", "1");
        using var response = await browser.SendAsync(request, Cancel);
        JsonElement? body = response.StatusCode == HttpStatusCode.NoContent ? null : await response.Content.ReadFromJsonAsync<JsonElement>(Cancel);
        return (response.StatusCode, body);
    }

    internal static Task<(HttpStatusCode Status, JsonElement? Body)> DeclareAsync(HttpClient browser, Dictionary<string, string> fields) =>
        SendAsync(browser, HttpMethod.Post, OutputsPath, fields, ThesisScenario.Pdf());

    internal async Task<Guid> DeclareAsync(string? title = null, string role = Lead, int totalAuthors = 3, HttpClient? browser = null,
        string category = "SCOPUS")
    {
        var (status, body) = await DeclareAsync(browser ?? Author, Declaration(title ?? NewTitle(), role, totalAuthors, category: category));
        Assert.Equal(HttpStatusCode.OK, status);
        return body!.Value.GetProperty("id").GetGuid();
    }

    internal async Task<HttpStatusCode> EditAsync(Guid id, Dictionary<string, string> fields, HttpClient? browser = null, string? version = null)
    {
        fields["version"] = version ?? await ReadVersionAsync(id);
        return (await SendAsync(browser ?? Author, HttpMethod.Put, $"{OutputsPath}/{id}", fields, null)).Status;
    }

    internal async Task<(HttpStatusCode Status, string? Detail)> ReviewAsync(HttpClient browser, Guid id, string step, string? reason = null) =>
        await LecturerScenario.WriteAsync(browser, HttpMethod.Post, $"{OutputsPath}/{id}/{step}", new { reason, version = await ReadVersionAsync(id) }, true);

    internal static Task<(HttpStatusCode Status, string? Detail)> JoinAsync(HttpClient browser, Guid id, string role = CoAuthor) =>
        LecturerScenario.WriteAsync(browser, HttpMethod.Post, $"{OutputsPath}/{id}/join", new { role }, true);

    internal async Task ConfirmOnlyRequestAsync(Guid id, HttpClient? declarer = null)
    {
        var browser = declarer ?? Author;
        var request = Assert.Single((await ReadAsync(id, browser)).GetProperty("requests").EnumerateArray());
        Assert.Equal(Done, await ReviewAsync(browser, id, $"authors/{request.GetProperty("id").GetGuid()}/confirm"));
    }

    internal static Task<(HttpStatusCode Status, string? Detail)> LeaveAsync(HttpClient browser, Guid id) =>
        LecturerScenario.WriteAsync(browser, HttpMethod.Delete, $"{OutputsPath}/{id}/join", null, true);

    internal async Task<Guid> ApproveNewAsync()
    {
        var id = await DeclareAsync();
        Assert.Equal(Done, await ReviewAsync(Secretary, id, "verify"));
        Assert.Equal(Done, await ReviewAsync(Dean, id, "approve"));
        return id;
    }

    internal static Task<JsonElement> GetAsync(HttpClient browser, string path) => browser.GetFromJsonAsync<JsonElement>(path, Cancel);

    internal Task<JsonElement> ReadAsync(Guid id, HttpClient? browser = null) => GetAsync(browser ?? Dean, $"{OutputsPath}/{id}");

    internal async Task<string> ReadVersionAsync(Guid id) => (await ReadAsync(id)).GetProperty("version").GetString()!;

    internal async Task<string> ReadStatusAsync(Guid id) => (await ReadAsync(id)).GetProperty("output").GetProperty("status").GetString()!;

    internal static async Task<HttpStatusCode> StatusAsync(HttpClient browser, string path)
    {
        using var response = await browser.GetAsync(path, Cancel);
        return response.StatusCode;
    }
}
