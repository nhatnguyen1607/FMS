using System.Net.Http.Json;
using Fms.Api.Features.Auth;
using Fms.Api.Tests;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

[assembly: AssemblyFixture(typeof(DatabaseFixture))]

namespace Fms.Api.Tests;

/// <summary>Creates a temporary database on the server named by FMS_TEST_DB and drops it afterwards.</summary>
public sealed class DatabaseFixture : IAsyncLifetime
{
    private const string Password = "only-for-automated-tests";
    private readonly string? server = Environment.GetEnvironmentVariable("FMS_TEST_DB");
    private readonly string databaseName = $"fms_test_{Guid.NewGuid():N}";
    private readonly Dictionary<string, HttpClient> browsers = [];
    private ApiFactory? api;

    internal bool IsAvailable => !string.IsNullOrWhiteSpace(server);
    internal Guid OwnFaculty { get; private set; }
    internal Guid OtherFaculty { get; private set; }
    internal Guid OwnDepartment { get; private set; }
    internal Guid SiblingDepartment { get; private set; }
    internal Guid OtherDepartment { get; private set; }
    internal Guid LecturerId { get; private set; }
    internal HttpClient Dean => BrowserFor("Dean");
    internal HttpClient Lecturer => BrowserFor("Lecturer");

    public async ValueTask InitializeAsync()
    {
        if (!IsAvailable)
        {
            if (Environment.GetEnvironmentVariable("CI") is not null)
                throw new InvalidOperationException("CI must set FMS_TEST_DB so the permission tests run.");
            return;
        }
        await RunOnServerAsync($"CREATE DATABASE {databaseName}");
        api = new ApiFactory(new NpgsqlConnectionStringBuilder(server) { Database = databaseName }.ConnectionString);

        var faculties = await Services.GetRequiredService<AccountStore>().ReadFacultiesAsync(null, CancellationToken.None);
        (OwnFaculty, OtherFaculty) = (faculties[0].Id, faculties[1].Id);
        var departmentName = $"Test department {Guid.NewGuid():N}";
        OwnDepartment = await CreateDepartmentAsync(OwnFaculty, departmentName);
        SiblingDepartment = await CreateDepartmentAsync(OwnFaculty, $"Test department {Guid.NewGuid():N}");
        OtherDepartment = await CreateDepartmentAsync(OtherFaculty, $"Test department {Guid.NewGuid():N}");

        await AddRoleAsync("test-dean", "Dean");
        await AddRoleAsync("test-vice-dean", "ViceDean", portfolio: "training");
        await AddRoleAsync("test-department-head", "DepartmentHead", department: departmentName);
        LecturerId = await AddRoleAsync("test-lecturer", "Lecturer");
        await AddRoleAsync("test-secretary", "Secretary");
        await AddRoleAsync("test-admin", "Admin");
        await AddRoleAsync("test-super-admin", "SuperAdmin");
    }

    public async ValueTask DisposeAsync()
    {
        if (api is null) return;
        await api.DisposeAsync();
        await RunOnServerAsync($"DROP DATABASE {databaseName} WITH (FORCE)");
    }

    internal IServiceProvider Services => api!.Services;
    internal HttpClient CreateBrowser() => api!.CreateBrowser();
    internal HttpClient BrowserFor(string role) => browsers[role];

    internal async Task<Guid> CreateAccountAsync(string username, string role, Guid? facultyId = null,
        string? department = null, string? portfolio = null)
    {
        var account = new Account(Guid.NewGuid(), username, username, null, null, role == "SuperAdmin", false);
        account = account with { PasswordHash = Services.GetRequiredService<IPasswordHasher<Account>>().HashPassword(account, Password) };
        if (account.IsSuperAdmin)
        {
            await using var connection = await Services.GetRequiredService<NpgsqlDataSource>().OpenConnectionAsync();
            await using var transaction = await connection.BeginTransactionAsync();
            await AccountStore.InsertAccountAsync(connection, transaction, account, CancellationToken.None);
            await transaction.CommitAsync();
            return account.Id;
        }

        var grant = new GrantRequest(null, facultyId ?? OwnFaculty, role, department, portfolio);
        return await Services.GetRequiredService<AccountStore>().CreateAccountAsync(account, grant, CancellationToken.None);
    }

    internal async Task<HttpClient> SignInAsync(string username)
    {
        var browser = api!.CreateBrowser(includeHeader: false);
        using var request = CreateWriteRequest(HttpMethod.Post, "/api/v1/auth/login", new { login = username, password = Password });
        try
        {
            using var response = await browser.SendAsync(request);
            response.EnsureSuccessStatusCode();
            return browser;
        }
        catch
        {
            browser.Dispose();
            throw;
        }
    }

    internal static HttpRequestMessage CreateWriteRequest(HttpMethod method, string path, object? body,
        bool includeHeader = true)
    {
        var request = new HttpRequestMessage(method, path);
        if (body is not null) request.Content = JsonContent.Create(body);
        if (includeHeader) request.Headers.Add("X-FMS-Request", "1");
        return request;
    }

    private async Task<Guid> AddRoleAsync(string username, string role, string? department = null, string? portfolio = null)
    {
        var id = await CreateAccountAsync(username, role, department: department, portfolio: portfolio);
        browsers.Add(role, await SignInAsync(username));
        return id;
    }

    private async Task<Guid> CreateDepartmentAsync(Guid facultyId, string name)
    {
        await using var command = Services.GetRequiredService<NpgsqlDataSource>().CreateCommand(
            "INSERT INTO fms_dashboard.departments(faculty_id, name) VALUES (@faculty, @name) RETURNING id");
        command.Parameters.AddWithValue("faculty", facultyId);
        command.Parameters.AddWithValue("name", name);
        return (Guid)(await command.ExecuteScalarAsync())!;
    }

    private async Task RunOnServerAsync(string sql)
    {
        await using var connection = new NpgsqlConnection(server);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        await command.ExecuteNonQueryAsync();
    }
}
