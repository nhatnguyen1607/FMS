using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Fms.Accounts.Services;
using Fms.Testing;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace Fms.Api.Tests;

public sealed class SampleAccountTests(DatabaseFixture database)
{
    private const string SamplePath = "/api/v1/auth/sample";
    private const string OptionsPath = "/api/v1/auth/options";
    private const string Computing = "Khoa học máy tính";
    private const string ArtificialIntelligence = "Trí tuệ nhân tạo và khoa học dữ liệu";
    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    private sealed record Expected(string Code, string Name, string Role, string? Faculty = null,
        string? Department = null, string? Portfolio = null);

    private static readonly Expected[] Standard =
    [
        new("adminit", "Admin IT (mẫu)", "Admin"),
        new("truongkhoa.khmt", "Trưởng khoa KHMT (mẫu)", "Dean", Computing),
        new("photruongkhoa.khmt", "Phó Trưởng khoa KHMT (mẫu)", "ViceDean", Computing, Portfolio: "training"),
        new("truongbomon.khmt", "Trưởng Bộ môn KHMT (mẫu)", "DepartmentHead", Computing, "Bộ môn mẫu"),
        new("giangvien.khmt", "Giảng viên KHMT (mẫu)", "Lecturer", Computing),
        new("giaovu.khmt", "Giáo vụ Khoa KHMT (mẫu)", "Secretary", Computing),
        new("truongkhoa.ttnt", "Trưởng khoa TTNT (mẫu)", "Dean", ArtificialIntelligence),
    ];

    [Theory]
    [InlineData(true, true, "localhost", true)]
    [InlineData(true, true, "127.0.0.1", true)]
    [InlineData(true, true, "::1", true)]
    [InlineData(false, true, "localhost", false)]
    [InlineData(true, false, "localhost", false)]
    [InlineData(true, true, "database.example.test", false)]
    [InlineData(true, true, "localhost,database.example.test", false)]
    public void Samples_require_development_flag_and_loopback(bool development, bool enabled, string host, bool expected)
    {
        Assert.Equal(expected, SampleAccounts.Enabled(development, enabled, new NpgsqlConnectionStringBuilder { Host = host }.ConnectionString));
    }

    [Theory]
    [InlineData("Production", true, "localhost")]
    [InlineData("Development", false, "localhost")]
    [InlineData("Development", true, "database.example.test")]
    public async Task Disabled_samples_leave_both_endpoint_and_database_empty(string environment, bool flag, string host)
    {
        await using var temporary = await CreateDatabaseAsync();
        await using var api = CreateFactory(temporary, environment, flag, host);
        using var browser = api.CreateBrowser();
        var options = await browser.GetFromJsonAsync<JsonElement>(OptionsPath, Cancel);
        Assert.Empty(options.GetProperty("samples").EnumerateArray());
        using var response = await browser.PostAsJsonAsync(SamplePath, new { code = "adminit" }, Cancel);
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);

        await using var command = api.Services.GetRequiredService<NpgsqlDataSource>().CreateCommand(
            "SELECT (SELECT count(*) FROM users) + (SELECT count(*) FROM departments)");
        Assert.Equal(0L, await command.ExecuteScalarAsync(Cancel));
    }

    [Fact]
    public async Task An_unreadable_body_is_a_bad_request_in_development_too()
    {
        await using var temporary = await CreateDatabaseAsync();
        await using var api = CreateFactory(temporary);
        using var browser = api.CreateBrowser();
        using var response = await browser.PostAsJsonAsync(SamplePath, new { code = 1 }, Cancel);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Starting_twice_keeps_sample_rows_and_assignments()
    {
        await using var temporary = await CreateDatabaseAsync();
        Guid[] ids;
        await using (var first = CreateFactory(temporary))
        {
            ids = await AssertStandardAsync(first);
            await using var previousSeed = first.Services.GetRequiredService<NpgsqlDataSource>().CreateCommand(
                "UPDATE users SET department_id=NULL WHERE staff_code=@code");
            previousSeed.Parameters.AddWithValue("code", "giangvien.khmt");
            Assert.Equal(1, await previousSeed.ExecuteNonQueryAsync(Cancel));
        }
        await using var second = CreateFactory(temporary);
        Assert.Equal(ids, await AssertStandardAsync(second));
        using var browser = second.CreateBrowser();
        using var signedIn = await browser.PostAsJsonAsync(SamplePath, new { code = "adminit" }, Cancel);
        using var signedOut = await browser.PostAsync("/api/v1/auth/logout", null, Cancel);
        Assert.Equal((HttpStatusCode.OK, HttpStatusCode.NoContent), (signedIn.StatusCode, signedOut.StatusCode));

        await using var command = second.Services.GetRequiredService<NpgsqlDataSource>().CreateCommand("""
            SELECT (SELECT count(*) FROM users), (SELECT count(*) FROM assignments), (SELECT count(*) FROM departments),
                (SELECT count(*) FROM audit_logs)
            """);
        await using var reader = await command.ExecuteReaderAsync(Cancel);
        Assert.True(await reader.ReadAsync(Cancel));
        Assert.Equal((7L, 7L, 1L, 0L), (reader.GetInt64(0), reader.GetInt64(1), reader.GetInt64(2), reader.GetInt64(3)));
    }

    [Fact]
    public async Task Sample_login_checks_the_fixed_list_header_and_rate_limit()
    {
        await using var temporary = await CreateDatabaseAsync();
        await using var api = CreateFactory(temporary);
        using var browser = api.CreateBrowser();
        using var missingHeader = api.CreateBrowser(includeHeader: false);
        var source = api.Services.GetRequiredService<NpgsqlDataSource>();
        await using var user = source.CreateCommand("""
            WITH added AS (
                INSERT INTO users (staff_code,full_name) VALUES (@code,@code) RETURNING id
            )
            INSERT INTO assignments (user_id,role) SELECT id,'Admin' FROM added
            """);
        const string outsideList = "real-staff";
        user.Parameters.AddWithValue("code", outsideList);
        await user.ExecuteNonQueryAsync(Cancel);
        using var badRequest = await missingHeader.PostAsJsonAsync(SamplePath, new { code = "adminit" }, Cancel);
        Assert.Equal(HttpStatusCode.BadRequest, badRequest.StatusCode);
        for (var attempt = 1; attempt <= 11; attempt++)
        {
            using var response = await browser.PostAsJsonAsync(SamplePath, new { code = outsideList }, Cancel);
            Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        }
        using var limited = await browser.PostAsJsonAsync(SamplePath, new { code = "adminit" }, Cancel);
        Assert.Equal(HttpStatusCode.TooManyRequests, limited.StatusCode);
    }

    private static async Task<Guid[]> AssertStandardAsync(ApiFactory api)
    {
        using var browser = api.CreateBrowser();
        var options = await browser.GetFromJsonAsync<JsonElement>(OptionsPath, Cancel);
        Assert.Equal<(string? Code, string? Name)>(Standard.Select(sample => ((string?)sample.Code, (string?)sample.Name)),
            options.GetProperty("samples").EnumerateArray().Select(sample => (
                sample.GetProperty("code").GetString(), sample.GetProperty("name").GetString())));
        var ids = new List<Guid>();
        foreach (var sample in Standard)
        {
            using var response = await browser.PostAsJsonAsync(SamplePath, new { code = sample.Code }, Cancel);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            var session = await response.Content.ReadFromJsonAsync<JsonElement>(Cancel);
            ids.Add(session.GetProperty("id").GetGuid());
            Assert.Equal(sample.Name, session.GetProperty("name").GetString());
            Assert.Equal(JsonValueKind.Null, session.GetProperty("email").ValueKind);
            var assignment = Assert.Single(session.GetProperty("assignments").EnumerateArray());
            Assert.Equal((sample.Role, sample.Faculty, sample.Department, sample.Portfolio),
                (assignment.GetProperty("role").GetString(), assignment.GetProperty("facultyName").GetString(),
                    assignment.GetProperty("departmentName").GetString(), assignment.GetProperty("portfolio").GetString()));
            Assert.Equal(assignment.GetProperty("id").GetGuid(), session.GetProperty("activeAssignment").GetProperty("id").GetGuid());
            var profile = await browser.GetFromJsonAsync<JsonElement>("/api/v1/auth/profile", Cancel);
            var workplace = sample.Code == "giangvien.khmt" ? "Bộ môn mẫu" : sample.Department;
            Assert.Equal(workplace, profile.GetProperty("departmentName").GetString());
            Assert.Equal(workplace is null ? null : sample.Faculty, profile.GetProperty("facultyName").GetString());
        }
        return [.. ids];
    }

    private static ApiFactory CreateFactory(TemporaryDatabase database, string environment = "Development",
        bool flag = true, string host = "localhost") =>
        new(new NpgsqlConnectionStringBuilder(database.ConnectionString) { Host = host }.ConnectionString,
            environment, flag, testDatabase: database.ConnectionString);

    private Task<TemporaryDatabase> CreateDatabaseAsync()
    {
        Assert.SkipUnless(database.IsAvailable, "Set FMS_TEST_DB to run the sample startup tests.");
        return database.CreateDatabaseAsync();
    }
}
