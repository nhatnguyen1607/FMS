using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Fms.Api.Tests;
using Fms.Testing;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using NpgsqlTypes;

[assembly: AssemblyFixture(typeof(DatabaseFixture))]

namespace Fms.Api.Tests;

/// <summary>Creates a temporary database on the server named by FMS_TEST_DB and drops it afterwards.</summary>
public sealed class DatabaseFixture : IAsyncLifetime
{
    private readonly string? server = Environment.GetEnvironmentVariable("FMS_TEST_DB");
    private readonly Dictionary<string, (Guid Id, HttpClient Browser)> users = [];
    private TemporaryDatabase? database;
    private ApiFactory? api;
    private FakeClamd? clamd;

    internal DirectoryInfo FilesFolder { get; } = Directory.CreateTempSubdirectory("fms-files-");
    internal bool IsAvailable => !string.IsNullOrWhiteSpace(server);
    internal Guid OwnFaculty { get; private set; }
    internal Guid OtherFaculty { get; private set; }
    internal Guid OwnDepartment { get; private set; }
    internal Guid OtherDepartment { get; private set; }
    internal HttpClient Dean => BrowserFor("Dean");
    internal HttpClient Admin => BrowserFor("Admin");
    internal IServiceProvider Services => api!.Services;
    internal NpgsqlDataSource Source => Services.GetRequiredService<NpgsqlDataSource>();

    public async ValueTask InitializeAsync()
    {
        if (!IsAvailable)
        {
            if (Environment.GetEnvironmentVariable("CI") is not null)
                throw new InvalidOperationException("CI must set FMS_TEST_DB so the permission tests run.");
            return;
        }
        database = await CreateDatabaseAsync();
        clamd = new FakeClamd();
        api = new ApiFactory(database.ConnectionString, filesFolder: FilesFolder.FullName, settings: clamd.Settings);

        await using var command = Source.CreateCommand("SELECT id FROM faculties ORDER BY name LIMIT 2");
        await using (var reader = await command.ExecuteReaderAsync())
        {
            await reader.ReadAsync();
            OwnFaculty = reader.GetGuid(0);
            await reader.ReadAsync();
            OtherFaculty = reader.GetGuid(0);
        }
        await using (var semesters = Source.CreateCommand("""
            INSERT INTO semesters (code, academic_year, starts_on, ends_on)
            VALUES ('20261', 2026, '2026-08-17', '2027-01-17'), ('20262', 2026, '2027-01-04', '2027-06-20')
            """))
            await semesters.ExecuteNonQueryAsync();
        OwnDepartment = await CreateDepartmentAsync(OwnFaculty);
        OtherDepartment = await CreateDepartmentAsync(OtherFaculty);

        await AddRoleAsync("Dean");
        await AddRoleAsync("ViceDean", portfolio: "training");
        await AddRoleAsync("DepartmentHead", department: OwnDepartment);
        await AddRoleAsync("Lecturer");
        await AddRoleAsync("Secretary");
        await AddRoleAsync("Admin");
    }

    public async ValueTask DisposeAsync()
    {
        foreach (var user in users.Values) user.Browser.Dispose();
        if (api is not null) await api.DisposeAsync();
        clamd?.Dispose();
        if (database is not null) await database.DisposeAsync();
        FilesFolder.Delete(recursive: true);
    }

    internal HttpClient CreateBrowser() => api!.CreateBrowser();
    internal HttpClient SignIn(Guid userId) => api!.CreateSignedInBrowser(userId);
    internal HttpClient BrowserFor(string role) => users[role].Browser;
    internal Guid UserFor(string role) => users[role].Id;

    internal async Task<Guid> CreateAccountAsync(string code, string? role = null, Guid? facultyId = null,
        Guid? department = null, string? portfolio = null, Guid? membership = null, string? email = null)
    {
        await using var command = Source.CreateCommand("""
            INSERT INTO users (staff_code, full_name, email, department_id)
            VALUES (@code, @code, @email, @department) RETURNING id
            """);
        command.Parameters.AddWithValue("code", code);
        command.Parameters.AddWithValue("email", NpgsqlDbType.Text, (object?)email ?? DBNull.Value);
        command.Parameters.AddWithValue("department", NpgsqlDbType.Uuid, (object?)membership ?? DBNull.Value);
        var id = (Guid)(await command.ExecuteScalarAsync())!;
        if (role is not null) await AddAssignmentAsync(id, role, facultyId, department, portfolio);
        return id;
    }

    internal async Task<Guid> AddAssignmentAsync(Guid userId, string role, Guid? facultyId = null,
        Guid? department = null, string? portfolio = null)
    {
        await using var command = Source.CreateCommand("""
            INSERT INTO assignments (user_id, role, faculty_id, department_id, portfolio)
            VALUES (@user, @role, @faculty, @department, @portfolio) RETURNING id
            """);
        command.Parameters.AddWithValue("user", userId);
        command.Parameters.AddWithValue("role", role);
        command.Parameters.AddWithValue("faculty", NpgsqlDbType.Uuid, role == "Admin" ? DBNull.Value : facultyId ?? OwnFaculty);
        command.Parameters.AddWithValue("department", NpgsqlDbType.Uuid, (object?)department ?? DBNull.Value);
        command.Parameters.AddWithValue("portfolio", NpgsqlDbType.Text, (object?)portfolio ?? DBNull.Value);
        return (Guid)(await command.ExecuteScalarAsync())!;
    }

    internal static HttpRequestMessage CreateWriteRequest(HttpMethod method, string path, object? body,
        bool includeHeader = true)
    {
        var request = new HttpRequestMessage(method, path);
        if (body is not null) request.Content = JsonContent.Create(body);
        if (includeHeader) request.Headers.Add("X-FMS-Request", "1");
        return request;
    }

    /// <summary>Sends a write request with the app header and returns its status.</summary>
    internal static async Task<HttpStatusCode> WriteAsync(HttpClient browser, HttpMethod method, string path, object? body = null)
    {
        using var request = CreateWriteRequest(method, path, body);
        using var response = await browser.SendAsync(request, TestContext.Current.CancellationToken);
        return response.StatusCode;
    }

    /// <summary>Reads the user list. Tests share a database, so each one searches for a text only its own people have.</summary>
    internal static async Task<JsonElement[]> FindUsersAsync(HttpClient browser, string search, string filters = "")
    {
        var page = await browser.GetFromJsonAsync<JsonElement>($"/api/v1/users?pageSize=100&search={Uri.EscapeDataString(search)}{filters}",
            TestContext.Current.CancellationToken);
        return [.. page.GetProperty("items").EnumerateArray()];
    }

    internal async Task LeaveSchoolAsync(Guid student, string status)
    {
        await using var command = Source.CreateCommand("""
            UPDATE students SET study_status=@status, status_decided_on='2026-12-01',
                status_semester_id=(SELECT id FROM semesters WHERE code='20261') WHERE id=@student
            """);
        command.Parameters.AddWithValue("student", student);
        command.Parameters.AddWithValue("status", status);
        await command.ExecuteNonQueryAsync();
    }

    internal async Task<Guid> CreateFacultyAsync(string? name = null)
    {
        await using var command = Source.CreateCommand("INSERT INTO faculties (name) VALUES (@name) RETURNING id");
        command.Parameters.AddWithValue("name", name ?? $"Test faculty {Guid.NewGuid():N}");
        return (Guid)(await command.ExecuteScalarAsync())!;
    }

    internal async Task<T> ReadAsync<T>(string sql, Guid id)
    {
        await using var command = Source.CreateCommand(sql);
        command.Parameters.AddWithValue("id", id);
        return (T)(await command.ExecuteScalarAsync())!;
    }

    internal sealed record HistoryRow(string Action, Guid? UserId, string RecordType, JsonElement? Old, JsonElement? New, IPAddress? Address);

    internal async Task<List<HistoryRow>> ReadHistoryAsync(Guid recordId)
    {
        await using var command = Source.CreateCommand("""
            SELECT action,user_id,record_type,old_value,new_value,ip_address FROM audit_logs
            WHERE record_id=@record ORDER BY created_at
            """);
        command.Parameters.AddWithValue("record", recordId);
        await using var reader = await command.ExecuteReaderAsync();
        var rows = new List<HistoryRow>();
        while (await reader.ReadAsync())
            rows.Add(new(reader.GetString(0), reader.IsDBNull(1) ? null : reader.GetGuid(1), reader.GetString(2),
                ReadJson(reader, 3), ReadJson(reader, 4), reader.IsDBNull(5) ? null : reader.GetFieldValue<IPAddress>(5)));
        return rows;
    }

    private static JsonElement? ReadJson(NpgsqlDataReader reader, int index) =>
        reader.IsDBNull(index) ? null : JsonSerializer.Deserialize<JsonElement>(reader.GetString(index));

    private async Task AddRoleAsync(string role, Guid? department = null, string? portfolio = null)
    {
        var id = await CreateAccountAsync($"test-{role}", role, department: department, portfolio: portfolio);
        users.Add(role, (id, SignIn(id)));
    }

    internal async Task<Guid> CreateDepartmentAsync(Guid facultyId)
    {
        await using var command = Source.CreateCommand("INSERT INTO departments (faculty_id, name) VALUES (@faculty,@name) RETURNING id");
        command.Parameters.AddWithValue("faculty", facultyId);
        command.Parameters.AddWithValue("name", $"Test department {Guid.NewGuid():N}");
        return (Guid)(await command.ExecuteScalarAsync())!;
    }

    internal Task<TemporaryDatabase> CreateDatabaseAsync() => TemporaryDatabase.CreateAsync(server!);
}
