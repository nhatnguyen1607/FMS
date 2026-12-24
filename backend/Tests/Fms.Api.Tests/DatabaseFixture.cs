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
    private ApiFactory? api;

    internal bool IsAvailable => !string.IsNullOrWhiteSpace(server);
    internal Guid OwnFaculty { get; private set; }
    internal Guid OtherFaculty { get; private set; }
    internal Guid OtherDepartment { get; private set; }
    internal HttpClient Dean { get; private set; } = null!;
    internal HttpClient Lecturer { get; private set; } = null!;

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
        await using var addDepartment = Services.GetRequiredService<NpgsqlDataSource>().CreateCommand(
            "INSERT INTO fms_dashboard.departments(faculty_id, name) VALUES (@faculty, 'Other department') RETURNING id");
        addDepartment.Parameters.AddWithValue("faculty", OtherFaculty);
        OtherDepartment = (Guid)(await addDepartment.ExecuteScalarAsync())!;

        await CreateAccountAsync("test-dean", "Dean");
        await CreateAccountAsync("test-lecturer", "Lecturer");
        Dean = await SignInAsync("test-dean");
        Lecturer = await SignInAsync("test-lecturer");
    }

    public async ValueTask DisposeAsync()
    {
        if (api is null) return;
        await api.DisposeAsync();
        await RunOnServerAsync($"DROP DATABASE {databaseName} WITH (FORCE)");
    }

    internal IServiceProvider Services => api!.Services;
    internal HttpClient CreateBrowser() => api!.CreateBrowser();

    internal async Task<Guid> CreateAccountAsync(string username, string role)
    {
        var account = new Account(Guid.NewGuid(), username, username, null, null, false, false);
        account = account with { PasswordHash = Services.GetRequiredService<IPasswordHasher<Account>>().HashPassword(account, Password) };
        var grant = new GrantRequest(null, OwnFaculty, role, null, null);
        return await Services.GetRequiredService<AccountStore>().CreateAccountAsync(account, grant, CancellationToken.None);
    }

    internal async Task<HttpClient> SignInAsync(string username)
    {
        var browser = CreateBrowser();
        var response = await browser.PostAsJsonAsync("/api/v1/auth/login", new { login = username, password = Password });
        response.EnsureSuccessStatusCode();
        return browser;
    }

    private async Task RunOnServerAsync(string sql)
    {
        await using var connection = new NpgsqlConnection(server);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        await command.ExecuteNonQueryAsync();
    }
}
