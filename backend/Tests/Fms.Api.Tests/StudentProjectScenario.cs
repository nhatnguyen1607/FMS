using System.Net;
using System.Text.Json;
using Fms.Shared.Infrastructure;
using static Fms.Api.Tests.LabScenario;

namespace Fms.Api.Tests;

internal sealed class StudentProjectScenario(DatabaseFixture database) : IDisposable
{
    internal const string Projects = "/api/v1/student-projects";
    internal const string Conferences = "/api/v1/conferences";
    internal const string Own = "Bạn là người lập nên người khác phải duyệt.";
    internal const string PastReview = "Đã qua bước duyệt nên không sửa được nữa. Cần được trả lại trước khi sửa.";
    internal static byte[] Pdf => ThesisScenario.Pdf();
    private readonly List<HttpClient> clients = [];
    internal Guid Faculty { get; private set; }
    internal Guid Department { get; private set; }
    internal Guid Student { get; private set; }
    internal Guid TeacherId { get; private set; }
    internal Guid DeanId { get; private set; }
    internal Guid SecretaryId { get; private set; }
    internal Guid ViceId { get; private set; }
    internal DateOnly Today { get; private set; }
    internal HttpClient Teacher { get; private set; } = null!;
    internal HttpClient Head { get; private set; } = null!;
    internal HttpClient OtherHead { get; private set; } = null!;
    internal HttpClient Training { get; private set; } = null!;
    internal HttpClient Vice { get; private set; } = null!;
    internal HttpClient Dean { get; private set; } = null!;
    internal HttpClient Secretary { get; private set; } = null!;

    internal static async Task<StudentProjectScenario> StartAsync(DatabaseFixture database, bool vice = true)
    {
        Assert.SkipUnless(database.IsAvailable, "Set FMS_TEST_DB to check student research.");
        var s = new StudentProjectScenario(database);
        s.Faculty = await database.CreateFacultyAsync();
        s.Department = await database.CreateDepartmentAsync(s.Faculty);
        s.Today = await database.ReadAsync<DateOnly>($"SELECT {VietnamDate.Today} WHERE @id IS NOT NULL", s.Faculty);
        s.Student = await s.StudentAsync();
        (s.TeacherId, s.Teacher) = await s.PersonAsync("Lecturer", membership: s.Department);
        (s.DeanId, s.Dean) = await s.PersonAsync("Dean");
        (s.SecretaryId, s.Secretary) = await s.PersonAsync("Secretary");
        if (vice) (s.ViceId, s.Vice) = await s.PersonAsync("ViceDean", portfolio: "research");
        (_, s.Training) = await s.PersonAsync("ViceDean", portfolio: "training");
        (_, s.Head) = await s.PersonAsync("DepartmentHead", s.Department);
        (_, s.OtherHead) = await s.PersonAsync("DepartmentHead", await database.CreateDepartmentAsync(s.Faculty));
        return s;
    }

    internal async Task<(Guid, HttpClient)> PersonAsync(string role, Guid? department = null, string? portfolio = null, Guid? membership = null)
    {
        var id = await database.CreateAccountAsync($"GV{Guid.NewGuid():N}", role, Faculty, department, portfolio, membership);
        var browser = database.SignIn(id);
        clients.Add(browser);
        return (id, browser);
    }

    internal async Task<Guid> StudentAsync(Guid? faculty = null)
    {
        await using var command = database.Source.CreateCommand("""
            INSERT INTO students (faculty_id,student_code,full_name) VALUES (@faculty,@code,'Nguyễn An') RETURNING id
            """);
        command.Parameters.AddWithValue("faculty", faculty ?? Faculty);
        command.Parameters.AddWithValue("code", Guid.NewGuid().ToString("N")[..14]);
        return (Guid)(await command.ExecuteScalarAsync(Cancel))!;
    }

    internal async Task LeaveAsync(Guid student, string status)
    {
        await using var command = database.Source.CreateCommand("""
            UPDATE students SET study_status=@status,status_decided_on=@day,
                status_semester_id=(SELECT id FROM semesters WHERE code='20261') WHERE id=@student
            """);
        command.Parameters.AddWithValue("student", student);
        command.Parameters.AddWithValue("status", status);
        command.Parameters.AddWithValue("day", Today);
        await command.ExecuteNonQueryAsync(Cancel);
    }

    internal object Draft(string title = "Đề tài", Guid? student = null, string? version = null, int days = 0, int year = 2026, object? members = null) =>
        new { title, academicYear = year, dueOn = Today.AddDays(days), members = members ?? new[] { new { studentId = student ?? Student, isLeader = true } }, version };

    internal Dictionary<string, string> Plan(string name = "Hội thảo", int days = 0, string version = "", string place = "Phòng A") =>
        new() { ["name"] = name, ["place"] = place, ["heldOn"] = Today.AddDays(days).ToString("yyyy-MM-dd"), ["version"] = version };

    internal async Task<string> RegisterAsync(string title = "Đề tài", HttpClient? teacher = null, int days = 0) =>
        $"{Projects}/{Id(await SendAsync(teacher ?? Teacher, HttpMethod.Post, Projects, Draft(title, days: days)))}";

    internal async Task<string> ConferenceAsync(string name = "Hội thảo", int days = 0) =>
        $"{Conferences}/{Id(await FormAsync(Secretary, Conferences, Plan(name, days), Pdf))}";

    internal static async Task<(HttpStatusCode Status, JsonElement Body)> FormAsync(HttpClient browser, string path,
        Dictionary<string, string> fields, byte[]? file, bool edit = false, bool header = true)
    {
        var (status, body) = await ResearchScenario.SendAsync(browser, edit ? HttpMethod.Put : HttpMethod.Post, path, fields, file, header);
        return (status, body ?? default);
    }

    internal Task<string> Version(string path) => VersionAsync(Dean, path);

    internal async Task<(HttpStatusCode Status, JsonElement Body)> Decide(HttpClient browser, string path, string action,
        string? version = null, string reason = "Bổ sung") =>
        await SendAsync(browser, HttpMethod.Post, $"{path}/{action}", new { version = version ?? await Version(path), reason });

    internal async Task<(HttpStatusCode Status, JsonElement Body)> Upload(HttpClient browser, string path, string action,
        string result = "PASSED", byte[]? file = null, string? version = null) =>
        await FormAsync(browser, $"{path}/{action}", new() { ["version"] = version ?? await Version(path), ["result"] = result }, file ?? Pdf);

    internal static Guid Key(string path) => Guid.Parse(path.Split('/')[^1]);

    internal async Task CheckLogAsync(string path, string name, string[] actions, params (string Kind, Guid User)[] expected)
    {
        var prefix = path.StartsWith(Projects, StringComparison.Ordinal) ? "student_project" : "conference";
        var history = await GetAsync(database.Admin, $"/api/v1/audit-logs?recordType={prefix}s&search={Uri.EscapeDataString(name)}");
        var rows = history.GetProperty("items").EnumerateArray().ToArray();
        Assert.Equal(actions.Reverse().Select(action => $"{prefix}.{action}"), rows.Select(row => row.GetProperty("action").GetString()));
        Assert.All(rows, row =>
        {
            Assert.Equal(name, row.GetProperty("recordName").GetString());
            Assert.True(row.GetProperty("valuesHidden").GetBoolean());
            Assert.Equal(JsonValueKind.Null, row.GetProperty("newValue").ValueKind);
        });
        Assert.All(await database.ReadHistoryAsync(Key(path)), row =>
        {
            var value = row.New!.Value;
            Assert.NotNull(value.GetProperty("state").GetString());
            Assert.DoesNotContain(Key(path).ToString(), value.ToString(), StringComparison.Ordinal);
            if (prefix == "student_project") Assert.StartsWith("Nguyễn An (", value.GetProperty("leader").GetString(), StringComparison.Ordinal);
            else Assert.EndsWith(".pdf", value.GetProperty("planFile").GetString(), StringComparison.Ordinal);
        });
        await using var command = database.Source.CreateCommand("SELECT kind,user_id FROM notifications WHERE record_id=@id ORDER BY created_at");
        command.Parameters.AddWithValue("id", Key(path));
        var messages = await Sql.ReadAllAsync(command, row => (row.GetString(0), row.GetGuid(1)), Cancel);
        Assert.Equal(expected.Select(pair => ($"{prefix}.{pair.Kind}", pair.User)), messages);
    }

    public void Dispose()
    {
        foreach (var client in clients) client.Dispose();
    }
}
