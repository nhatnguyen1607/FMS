using System.Net.Http.Json;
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
        api = new ApiFactory(database.ConnectionString);

        await using var command = Source.CreateCommand("SELECT id FROM faculties ORDER BY name LIMIT 2");
        await using (var reader = await command.ExecuteReaderAsync())
        {
            await reader.ReadAsync();
            OwnFaculty = reader.GetGuid(0);
            await reader.ReadAsync();
            OtherFaculty = reader.GetGuid(0);
        }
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
        if (database is not null) await database.DisposeAsync();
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
