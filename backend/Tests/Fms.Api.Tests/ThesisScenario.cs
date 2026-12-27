using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using NpgsqlTypes;

namespace Fms.Api.Tests;

/// <summary>A faculty of its own with two departments, so parallel tests never see each other's theses.</summary>
internal sealed class ThesisScenario
{
    internal const string ThesesPath = "/api/v1/theses";
    internal const string CouncilsPath = "/api/v1/thesis-councils";
    internal static readonly string[] Dates = ["2020-01-10", "2099-02-10", "2099-03-10", "2099-04-10"];
    internal static readonly (HttpStatusCode, string?) Done = (HttpStatusCode.NoContent, null);
    private static CancellationToken Cancel => TestContext.Current.CancellationToken;
    private readonly DatabaseFixture database;
    private readonly string tag = Guid.NewGuid().ToString("N")[..8];
    private int count;

    private ThesisScenario(DatabaseFixture database) => this.database = database;

    internal Guid Faculty { get; private set; }
    internal Guid Department { get; private set; }
    internal Guid OtherDepartment { get; private set; }
    internal Guid Semester { get; private set; }
    internal Guid NextSemester { get; private set; }
    internal Guid SupervisorId { get; private set; }
    internal Guid ReviewerId { get; private set; }
    internal Guid SecretaryOfCouncilId { get; private set; }
    internal HttpClient Supervisor { get; private set; } = null!;
    internal HttpClient Reviewer { get; private set; } = null!;
    internal HttpClient SecretaryOfCouncil { get; private set; } = null!;
    internal HttpClient Head { get; private set; } = null!;
    internal HttpClient OtherHead { get; private set; } = null!;
    internal HttpClient Dean { get; private set; } = null!;
    internal HttpClient Secretary { get; private set; } = null!;

    internal static async Task<ThesisScenario> CreateAsync(DatabaseFixture database)
    {
        Assert.SkipUnless(database.IsAvailable, "Set FMS_TEST_DB to run the thesis tests.");
        var scenario = new ThesisScenario(database);
        await scenario.FillAsync();
        return scenario;
    }

    private async Task FillAsync()
    {
        Faculty = await database.CreateFacultyAsync();
        Department = await database.CreateDepartmentAsync(Faculty);
        OtherDepartment = await database.CreateDepartmentAsync(Faculty);
        Semester = await database.ReadAsync<Guid>("SELECT id FROM semesters WHERE code='20261' AND @id IS NOT NULL", Faculty);
        NextSemester = await database.ReadAsync<Guid>("SELECT id FROM semesters WHERE code='20262' AND @id IS NOT NULL", Faculty);
        (SupervisorId, Supervisor) = await AddPersonAsync("Lecturer");
        (ReviewerId, Reviewer) = await AddPersonAsync("Lecturer");
        (SecretaryOfCouncilId, SecretaryOfCouncil) = await AddPersonAsync("Lecturer");
        (_, Head) = await AddPersonAsync("DepartmentHead", Department);
        (_, OtherHead) = await AddPersonAsync("DepartmentHead", OtherDepartment);
        (_, Dean) = await AddPersonAsync("Dean");
        (_, Secretary) = await AddPersonAsync("Secretary");
    }

    internal async Task<(Guid Id, HttpClient Browser)> AddPersonAsync(string role, Guid? department = null, string? portfolio = null)
    {
        var id = await database.CreateAccountAsync($"{tag}-{role}-{++count}", role, Faculty, department, portfolio);
        return (id, database.SignIn(id));
    }

    internal async Task<Guid> AddStudentAsync(Guid? faculty = null)
    {
        await using var command = database.Source.CreateCommand(
            "INSERT INTO students (faculty_id, student_code, full_name) VALUES (@faculty, @code, @code) RETURNING id");
        command.Parameters.AddWithValue("faculty", faculty ?? Faculty);
        command.Parameters.AddWithValue("code", $"S{tag}{++count}");
        return (Guid)(await command.ExecuteScalarAsync(Cancel))!;
    }

    /// <summary>A test value only. The school has not set a limit.</summary>
    internal async Task SetSupervisionLimitAsync(int limit, bool approved = true)
    {
        await using var command = database.Source.CreateCommand("""
            INSERT INTO faculty_rules (faculty_id, academic_year, kind, code, value, approved_by, approved_at)
            VALUES (@faculty, 2026, 'LIMIT', 'SUPERVISED_THESES', @limit, @by, CASE WHEN @by IS NULL THEN NULL ELSE now() END)
            """);
        command.Parameters.AddWithValue("faculty", Faculty);
        command.Parameters.AddWithValue("limit", limit);
        command.Parameters.AddWithValue("by", NpgsqlDbType.Uuid, approved ? SupervisorId : DBNull.Value);
        await command.ExecuteNonQueryAsync(Cancel);
    }

    internal object Registration(Guid student, Guid? semester = null, Guid? department = null, Guid? supervisor = null) => new
    {
        studentId = student, semesterId = semester ?? Semester, departmentId = department ?? Department,
        supervisorId = supervisor ?? SupervisorId, titleVi = "Đề tài mẫu", titleEn = "Sample topic", deadlines = Dates,
    };

    internal async Task<Guid> RegisterAsync(Guid? student = null, Guid? semester = null)
    {
        using var request = DatabaseFixture.CreateWriteRequest(HttpMethod.Post, ThesesPath,
            Registration(student ?? await AddStudentAsync(), semester));
        using var response = await Secretary.SendAsync(request, Cancel);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<JsonElement>(Cancel)).GetProperty("id").GetGuid();
    }

    internal async Task<(HttpStatusCode Status, string? Detail)> ApproveOutlineAsync(Guid thesis, HttpClient? browser = null) =>
        await WriteAsync(browser ?? Supervisor, HttpMethod.Post, $"{ThesesPath}/{thesis}/outline-approval", new { version = await ReadVersionAsync(thesis) });

    internal async Task<(HttpStatusCode Status, string? Detail)> UploadAsync(Guid thesis, HttpClient? browser = null, byte[]? content = null,
        string name = "Bản thảo.pdf", bool includeHeader = true) =>
        await UploadVersionAsync(thesis, await ReadVersionAsync(thesis), browser, content, name, includeHeader);

    internal async Task<(HttpStatusCode Status, string? Detail)> UploadVersionAsync(Guid thesis, string? version, HttpClient? browser = null,
        byte[]? content = null, string name = "Bản thảo.pdf", bool includeHeader = true)
    {
        using var form = new MultipartFormDataContent();
        if (version is not null) form.Add(new StringContent(version), "version");
        var file = new ByteArrayContent(content ?? Pdf());
        file.Headers.ContentType = new MediaTypeHeaderValue("application/pdf");
        form.Add(file, "file", name);
        using var request = new HttpRequestMessage(HttpMethod.Put, $"{ThesesPath}/{thesis}/draft") { Content = form };
        if (includeHeader) request.Headers.Add("X-FMS-Request", "1");
        using var response = await (browser ?? Supervisor).SendAsync(request, Cancel);
        var detail = response.IsSuccessStatusCode ? null
            : (await response.Content.ReadFromJsonAsync<JsonElement>(Cancel)).GetProperty("detail").GetString();
        return (response.StatusCode, detail);
    }

    internal static byte[] Pdf(string text = "sample") => Encoding.ASCII.GetBytes($"%PDF-1.7\n{text}\n%%EOF\n");

    internal async Task<(HttpStatusCode Status, string? Detail)> SaveRateAsync(Guid thesis, decimal rate, HttpClient? browser = null) =>
        await WriteAsync(browser ?? Secretary, HttpMethod.Put, $"{ThesesPath}/{thesis}/plagiarism",
            new { rate, version = await ReadVersionAsync(thesis) });

    internal async Task<(HttpStatusCode Status, string? Detail)> ChooseReviewerAsync(Guid thesis, Guid reviewer, HttpClient? browser = null) =>
        await WriteAsync(browser ?? Head, HttpMethod.Put, $"{ThesesPath}/{thesis}/reviewer",
            new { reviewerId = reviewer, version = await ReadVersionAsync(thesis) });

    internal async Task<(HttpStatusCode Status, string? Detail)> SaveScoresAsync(Guid thesis, decimal council = 8.25m, HttpClient? browser = null) =>
        await WriteAsync(browser ?? SecretaryOfCouncil, HttpMethod.Put, $"{ThesesPath}/{thesis}/scores",
            new { supervisor = 8.5m, reviewer = 7m, council, version = await ReadVersionAsync(thesis) });

    /// <summary>A thesis that may be defended and has a reviewer.</summary>
    internal async Task<Guid> PrepareAsync()
    {
        var thesis = await RegisterAsync();
        Assert.Equal(Done, await ApproveOutlineAsync(thesis));
        Assert.Equal(Done, await UploadAsync(thesis));
        Assert.Equal(Done, await SaveRateAsync(thesis, 20));
        Assert.Equal(Done, await ChooseReviewerAsync(thesis, ReviewerId));
        return thesis;
    }

    private object Chair => new { lecturerId = ReviewerId, role = "CHAIR" };

    internal object Council(Guid[] theses, object? version = null, bool withSecretary = true, string? name = null) => new
    {
        semesterId = Semester, name = name ?? $"Hội đồng {tag}{++count}", defendsAt = "2099-05-01T08:00:00+07:00", room = "A101",
        members = withSecretary ? [Chair, new { lecturerId = SecretaryOfCouncilId, role = "SECRETARY" }] : new[] { Chair },
        thesisIds = theses, version,
    };

    internal async Task<Guid> CreateCouncilAsync(params Guid[] theses)
    {
        using var request = DatabaseFixture.CreateWriteRequest(HttpMethod.Post, CouncilsPath, Council(theses));
        using var response = await Head.SendAsync(request, Cancel);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<JsonElement>(Cancel)).GetProperty("id").GetGuid();
    }

    internal async Task<(HttpStatusCode Status, string? Detail)> MoveAsync(HttpClient browser, Guid council, string step, string? reason = null) =>
        await WriteAsync(browser, HttpMethod.Post, $"{CouncilsPath}/{council}/{step}", new { reason, version = await ReadCouncilVersionAsync(council) });

    /// <summary>An approved council with one thesis in it.</summary>
    internal async Task<(Guid Council, Guid Thesis)> ApproveCouncilAsync()
    {
        var thesis = await PrepareAsync();
        var council = await CreateCouncilAsync(thesis);
        Assert.Equal(Done, await MoveAsync(Head, council, "submit"));
        Assert.Equal(Done, await MoveAsync(Dean, council, "approve"));
        return (council, thesis);
    }

    internal static Task<(HttpStatusCode Status, string? Detail)> WriteAsync(HttpClient browser, HttpMethod method, string path,
        object? body = null, bool includeHeader = true) => LecturerScenario.WriteAsync(browser, method, path, body, includeHeader);

    internal static Task<JsonElement> GetAsync(HttpClient browser, string path) => browser.GetFromJsonAsync<JsonElement>(path, Cancel);

    internal Task<JsonElement> ReadAsync(Guid thesis, HttpClient? browser = null) => GetAsync(browser ?? Secretary, $"{ThesesPath}/{thesis}");

    internal async Task<string> ReadVersionAsync(Guid thesis) => (await ReadAsync(thesis)).GetProperty("version").GetString()!;

    internal async Task<string> ReadCouncilVersionAsync(Guid council) =>
        (await GetAsync(Dean, $"{CouncilsPath}/{council}")).GetProperty("version").GetString()!;

    internal static int CurrentStep(JsonElement detail) => detail.GetProperty("thesis").GetProperty("step").GetInt32();
}
