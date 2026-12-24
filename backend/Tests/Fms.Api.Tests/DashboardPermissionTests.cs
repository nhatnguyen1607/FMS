using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Fms.Accounts.Data;
using Fms.Accounts.Models;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace Fms.Api.Tests;

public class DashboardPermissionTests
{
    private const string Api = "/api/v1";
    private const string Year = "2026-2027";
    private const string Period = $"academicYear={Year}&semester=1";
    private readonly DatabaseFixture database;
    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    public DashboardPermissionTests(DatabaseFixture database)
    {
        Assert.SkipUnless(database.IsAvailable, "Set FMS_TEST_DB to run the permission tests.");
        this.database = database;
    }

    public static TheoryData<string, string, bool> ReadAccess
    {
        get
        {
            (string Role, bool Summary, bool Academic, bool Approvals)[] roles =
            [
                ("Dean", true, true, true),
                ("ViceDean", true, true, false),
                ("DepartmentHead", true, true, false),
                ("Lecturer", true, true, false),
                ("Secretary", true, true, false),
                ("Admin", true, false, false),
                ("SuperAdmin", false, false, false),
            ];
            var cases = new TheoryData<string, string, bool>();
            foreach (var (role, summary, academic, approvals) in roles)
            {
                cases.Add(role, "summary", summary);
                cases.Add(role, "workload-by-department", academic);
                cases.Add(role, "early-warnings", academic);
                cases.Add(role, "pending-approvals", approvals);
            }
            return cases;
        }
    }

    [Theory]
    [MemberData(nameof(ReadAccess))]
    public async Task Dashboard_reads_enforce_role_permissions(string role, string endpoint, bool allowed)
    {
        using var response = await database.BrowserFor(role).GetAsync($"{Api}/dashboard/{endpoint}?{Period}", Cancel);

        Assert.Equal(allowed ? HttpStatusCode.OK : HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Theory]
    [InlineData("Dean", true)]
    [InlineData("ViceDean", true)]
    [InlineData("DepartmentHead", false)]
    [InlineData("Lecturer", false)]
    [InlineData("Secretary", true)]
    [InlineData("Admin", false)]
    [InlineData("SuperAdmin", false)]
    public async Task Report_generation_enforces_role_permissions(string role, bool allowed)
    {
        using var request = ReportRequest(includeHeader: true);
        using var response = await database.BrowserFor(role).SendAsync(request, Cancel);

        Assert.Equal(allowed ? HttpStatusCode.OK : HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Report_generation_requires_the_app_header()
    {
        using var request = ReportRequest(includeHeader: false);
        using var response = await database.Dean.SendAsync(request, Cancel);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Theory]
    [InlineData("Dean", 2031, 70, 3)]
    [InlineData("DepartmentHead", 2032, 30, 2)]
    [InlineData("Lecturer", 2033, 10, 1)]
    public async Task Dashboard_returns_only_metrics_and_warnings_from_the_active_scope(
        string role, int year, int expectedHours, int visibleWarnings)
    {
        var warningIds = await SeedDashboardAsync(year);
        var browser = database.BrowserFor(role);
        var period = $"academicYear={year}-{year + 1}&semester=1";

        var summary = await browser.GetFromJsonAsync<JsonElement>($"{Api}/dashboard/summary?{period}", Cancel);
        var workload = await browser.GetFromJsonAsync<JsonElement>($"{Api}/dashboard/workload-by-department?{period}", Cancel);
        var warnings = await browser.GetFromJsonAsync<JsonElement>($"{Api}/dashboard/early-warnings?{period}", Cancel);

        Assert.Equal((decimal)expectedHours, summary.GetProperty("metrics").GetProperty("teachingHours").GetProperty("completed").GetDecimal());
        Guid[] expectedWorkloadIds = role switch
        {
            "Dean" => [database.OwnDepartment, database.SiblingDepartment],
            "DepartmentHead" => [database.OwnDepartment],
            "Lecturer" => [database.LecturerId],
            _ => throw new ArgumentOutOfRangeException(nameof(role), role, null),
        };
        Assert.Equal(expectedWorkloadIds.Order(), workload.EnumerateArray().Select(row => row.GetProperty("id").GetGuid()).Order());
        Assert.Equal((decimal)expectedHours, workload.EnumerateArray().Sum(row => row.GetProperty("teachingHours").GetProperty("completed").GetDecimal()));
        Assert.Equal(warningIds.Take(visibleWarnings).Order(),
            warnings.EnumerateArray().Select(warning => warning.GetProperty("id").GetGuid()).Order());
    }

    private async Task<Guid[]> SeedDashboardAsync(int year)
    {
        var peer = await database.CreateAccountAsync($"test-peer-{Guid.NewGuid():N}", "Lecturer");
        var accounts = database.Services.GetRequiredService<AccountStore>();
        await accounts.GrantAsync(peer, new GrantRequest(null, database.OtherFaculty, "Lecturer", null, null), Cancel);

        (Guid Department, Guid Lecturer, decimal Hours)[] rows =
        [
            (database.OwnDepartment, database.LecturerId, 10),
            (database.OwnDepartment, peer, 20),
            (database.SiblingDepartment, peer, 40),
            (database.OtherDepartment, peer, 80),
        ];
        var warnings = new List<Guid>();
        var source = database.Services.GetRequiredService<NpgsqlDataSource>();
        foreach (var (department, lecturer, hours) in rows)
        {
            var warning = Guid.NewGuid();
            await using var command = source.CreateCommand("""
                INSERT INTO fms_dashboard.period_metrics
                    (department_id, start_year, semester, user_id, metric, numerator, denominator)
                VALUES (@department, @year, 1, @lecturer, 'teaching_hours', @hours, 100);
                INSERT INTO fms_dashboard.warnings
                    (id, department_id, start_year, semester, user_id, portfolio, kind, severity,
                     title, subject, description, current_value, threshold, occurred_at)
                VALUES (@warning, @department, @year, 1, @lecturer, 'training', 'thesisOverdue', 'attention',
                        @title, 'Test subject', 'Test description', 'Test value', 'Test threshold', now());
                """);
            command.Parameters.AddWithValue("department", department);
            command.Parameters.AddWithValue("year", year);
            command.Parameters.AddWithValue("lecturer", lecturer);
            command.Parameters.AddWithValue("hours", hours);
            command.Parameters.AddWithValue("warning", warning);
            command.Parameters.AddWithValue("title", $"Test warning {warning:N}");
            await command.ExecuteNonQueryAsync(Cancel);
            warnings.Add(warning);
        }
        return [.. warnings];
    }

    private static HttpRequestMessage ReportRequest(bool includeHeader) =>
        DatabaseFixture.CreateWriteRequest(HttpMethod.Post, $"{Api}/reports/generate",
            new { template = "accreditation", format = "xlsx", filters = new { academicYear = Year, semester = "1" } },
            includeHeader);
}
