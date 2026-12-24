using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Fms.Accounts;
using Fms.Accounts.Data;
using Fms.Accounts.Models;
using Fms.Faculties.Data;
using Fms.Testing;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace Fms.Api.Tests;

public sealed class ModuleBehaviorTests(DatabaseFixture database)
{
    private const string Administration = "/api/v1/administration";
    private static CancellationToken Cancel => TestContext.Current.CancellationToken;
    private AccountStore Accounts => database.Services.GetRequiredService<AccountStore>();
    private NpgsqlDataSource Source => database.Services.GetRequiredService<NpgsqlDataSource>();
    private HttpClient SuperAdmin => database.BrowserFor("SuperAdmin");

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task A_faculty_with_assignments_or_departments_cannot_be_deleted(bool hasAssignment)
    {
        RequireDatabase();
        var faculty = await CreateFacultyAsync();
        if (hasAssignment)
        {
            await database.CreateAccountAsync(UniqueName(), "Lecturer", faculty);
        }
        else
        {
            await using var command = Source.CreateCommand("INSERT INTO fms_faculties.departments(faculty_id, name) VALUES (@faculty, @name)");
            command.Parameters.AddWithValue("faculty", faculty);
            command.Parameters.AddWithValue("name", UniqueName());
            await command.ExecuteNonQueryAsync(Cancel);
        }
        using var request = DatabaseFixture.CreateWriteRequest(HttpMethod.Delete, $"{Administration}/faculties/{faculty}", null);
        using var response = await SuperAdmin.SendAsync(request, Cancel);

        await AssertProblemAsync(response, HttpStatusCode.Conflict,
            "Khoa đang được dùng trong phân quyền hoặc dữ liệu nghiệp vụ. Cần xử lý các liên kết đó trước khi xóa Khoa.");
    }

    [Fact]
    public async Task A_missing_faculty_prevents_account_creation_and_rolls_back_the_new_account()
    {
        RequireDatabase();
        var username = UniqueName();
        using var request = DatabaseFixture.CreateWriteRequest(HttpMethod.Post, $"{Administration}/accounts",
            new { username, name = username, email = $"{username}@example.test", facultyId = Guid.NewGuid(), role = "Lecturer" });
        using var response = await SuperAdmin.SendAsync(request, Cancel);

        await AssertProblemAsync(response, HttpStatusCode.NotFound, "Khoa đã chọn không còn tồn tại.");
        Assert.Null(await Accounts.FindLoginAsync(username, Cancel));
    }

    [Fact]
    public async Task A_missing_faculty_prevents_an_assignment()
    {
        RequireDatabase();
        var login = UniqueName();
        await database.CreateAccountAsync(login, "Lecturer");
        using var request = DatabaseFixture.CreateWriteRequest(HttpMethod.Post, $"{Administration}/assignments",
            new { login, facultyId = Guid.NewGuid(), role = "Secretary" });
        using var response = await SuperAdmin.SendAsync(request, Cancel);

        await AssertProblemAsync(response, HttpStatusCode.NotFound, "Tài khoản hoặc Khoa không còn tồn tại.");
    }

    [Fact]
    public async Task An_orphan_assignment_ends_access_and_is_absent_from_overview()
    {
        RequireDatabase();
        var username = UniqueName();
        var account = await database.CreateAccountAsync(username, "Lecturer");
        using var browser = await database.SignInAsync(username);
        await using var command = Source.CreateCommand("UPDATE fms_access.assignments SET faculty_id=@missing WHERE user_id=@user");
        command.Parameters.AddWithValue("missing", Guid.NewGuid());
        command.Parameters.AddWithValue("user", account);
        Assert.Equal(1, await command.ExecuteNonQueryAsync(Cancel));

        using var response = await browser.GetAsync("/api/v1/auth/me", Cancel);
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        var overview = await SuperAdmin.GetFromJsonAsync<JsonElement>($"{Administration}/overview", Cancel);
        Assert.Empty(OverviewAccount(overview, account).GetProperty("assignments").EnumerateArray());
    }

    [Fact]
    public async Task Login_and_overview_use_database_faculty_order_then_role_order()
    {
        RequireDatabase();
        var username = UniqueName();
        var first = await CreateFacultyAsync($"ổ {UniqueName()}");
        var second = await CreateFacultyAsync($"Z {UniqueName()}");
        var account = await database.CreateAccountAsync(username, "Lecturer", second);
        await Accounts.GrantAsync(account, new(null, first, "Lecturer", null, null), Cancel);
        await Accounts.GrantAsync(account, new(null, first, "Dean", null, null), Cancel);
        await using var command = Source.CreateCommand("""
            SELECT a.id FROM fms_access.assignments a JOIN fms_faculties.faculties f ON f.id=a.faculty_id
            WHERE a.user_id=@user ORDER BY f.name,a.role,a.id
            """);
        command.Parameters.AddWithValue("user", account);
        var expected = new List<Guid>();
        await using (var rows = await command.ExecuteReaderAsync(Cancel))
            while (await rows.ReadAsync(Cancel)) expected.Add(rows.GetGuid(0));
        Assert.Equal(3, expected.Count);

        using var browser = await database.SignInAsync(username);
        var session = await browser.GetFromJsonAsync<JsonElement>("/api/v1/auth/me", Cancel);
        var overview = await SuperAdmin.GetFromJsonAsync<JsonElement>($"{Administration}/overview", Cancel);
        Assert.Equal(expected[0], session.GetProperty("activeAssignment").GetProperty("id").GetGuid());
        Assert.Equal(expected, AssignmentIds(session));
        Assert.Equal(expected, AssignmentIds(OverviewAccount(overview, account)));
    }

    [Fact]
    public async Task A_quota_warning_keeps_its_row_when_the_account_name_is_missing()
    {
        RequireDatabase();
        var unknown = Guid.NewGuid();
        await using var command = Source.CreateCommand("""
            INSERT INTO fms_dashboard.period_metrics (department_id,start_year,semester,user_id,metric,numerator,denominator)
            VALUES (@department,@year,1,@unknown,'teaching_hours',160,100),
                   (@department,@year,1,@known,'teaching_hours',160,100)
            """);
        command.Parameters.AddWithValue("department", database.OwnDepartment);
        command.Parameters.AddWithValue("year", 2040);
        command.Parameters.AddWithValue("unknown", unknown);
        command.Parameters.AddWithValue("known", database.LecturerId);
        await command.ExecuteNonQueryAsync(Cancel);

        var warnings = await database.Dean.GetFromJsonAsync<JsonElement>(
            "/api/v1/dashboard/early-warnings?academicYear=2040-2041&semester=1", Cancel);
        var subjects = warnings.EnumerateArray().ToDictionary(row => row.GetProperty("id").GetString()!,
            row => row.GetProperty("subject").GetString());
        Assert.Equal(2, subjects.Count);
        Assert.Equal("Không rõ tên", subjects[$"quota:{database.OwnDepartment}:{unknown}:2040:1"]);
        Assert.Equal("test-lecturer", subjects[$"quota:{database.OwnDepartment}:{database.LecturerId}:2040:1"]);
    }

    [Fact]
    public async Task Dashboard_departments_and_workload_follow_database_name_order()
    {
        RequireDatabase();
        await using var command = Source.CreateCommand("""
            INSERT INTO fms_dashboard.period_metrics (department_id,start_year,semester,user_id,metric,numerator,denominator)
            VALUES (@sibling,@year,1,@user,'teaching_hours',20,100), (@own,@year,1,@user,'teaching_hours',10,100);
            SELECT id FROM fms_faculties.departments WHERE faculty_id=@faculty ORDER BY name;
            """);
        command.Parameters.AddWithValue("sibling", database.SiblingDepartment);
        command.Parameters.AddWithValue("own", database.OwnDepartment);
        command.Parameters.AddWithValue("year", 2041);
        command.Parameters.AddWithValue("user", database.LecturerId);
        command.Parameters.AddWithValue("faculty", database.OwnFaculty);
        var expected = new List<Guid>();
        await using (var rows = await command.ExecuteReaderAsync(Cancel))
            while (await rows.ReadAsync(Cancel)) expected.Add(rows.GetGuid(0));
        Assert.Equal(2, expected.Count);

        const string period = "academicYear=2041-2042&semester=1";
        var summary = await database.Dean.GetFromJsonAsync<JsonElement>($"/api/v1/dashboard/summary?{period}", Cancel);
        var workload = await database.Dean.GetFromJsonAsync<JsonElement>($"/api/v1/dashboard/workload-by-department?{period}", Cancel);
        Assert.Equal(expected, summary.GetProperty("departments").EnumerateArray().Select(row => row.GetProperty("id").GetGuid()));
        Assert.Equal(expected, workload.EnumerateArray().Select(row => row.GetProperty("id").GetGuid()));
    }

    [Fact]
    public async Task Sample_accounts_can_be_seeded_and_their_passwords_reset()
    {
        RequireDatabase();
        await using var temporary = await database.CreateDatabaseAsync();
        await using var api = new ApiFactory(temporary.ConnectionString);
        var file = Path.Combine(Path.GetTempPath(), $"fms-samples-{Guid.NewGuid():N}.txt");
        try
        {
            await AccountsModule.SeedSamplesAsync(api.Services, file, resetPasswords: false);
            Assert.True(File.Exists(file));
            var accounts = api.Services.GetRequiredService<AccountStore>();
            var lecturer = await accounts.FindLoginAsync("giangvien", Cancel);
            Assert.NotNull(lecturer);
            var session = await accounts.FindSessionAsync(lecturer.Id, null, Cancel);
            Assert.Equal("Khoa học máy tính", session?.Active?.FacultyName);

            var source = api.Services.GetRequiredService<NpgsqlDataSource>();
            await using var clear = source.CreateCommand("UPDATE fms_access.users SET password_hash=NULL WHERE is_sample");
            Assert.Equal(8, await clear.ExecuteNonQueryAsync(Cancel));
            await AccountsModule.SeedSamplesAsync(api.Services, file, resetPasswords: true);
            await using var count = source.CreateCommand("SELECT count(*) FROM fms_access.users WHERE is_sample AND password_hash IS NOT NULL");
            Assert.Equal(8L, await count.ExecuteScalarAsync(Cancel));
        }
        finally
        {
            File.Delete(file);
        }
    }

    private void RequireDatabase() => Assert.SkipUnless(database.IsAvailable, "Set FMS_TEST_DB to run the module tests.");

    private async Task<Guid> CreateFacultyAsync(string? name = null)
    {
        var faculty = await database.Services.GetRequiredService<FacultyStore>().SaveFacultyAsync(null, name ?? UniqueName(), Cancel);
        return faculty!.Id;
    }

    private static JsonElement OverviewAccount(JsonElement overview, Guid account) =>
        Assert.Single(overview.GetProperty("accounts").EnumerateArray(), row => row.GetProperty("id").GetGuid() == account);

    private static IEnumerable<Guid> AssignmentIds(JsonElement account) =>
        account.GetProperty("assignments").EnumerateArray().Select(row => row.GetProperty("id").GetGuid());

    private static async Task AssertProblemAsync(HttpResponseMessage response, HttpStatusCode status, string detail)
    {
        Assert.Equal(status, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>(Cancel);
        Assert.Equal(detail, problem.GetProperty("detail").GetString());
    }

    private static string UniqueName() => $"test-{Guid.NewGuid():N}";
}
