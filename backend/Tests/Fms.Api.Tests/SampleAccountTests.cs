using Fms.Accounts;
using Fms.Accounts.Data;
using Fms.Accounts.Endpoints;
using Fms.Accounts.Models;
using Fms.Accounts.Services;
using Fms.Faculties.Interfaces;
using Fms.Testing;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace Fms.Api.Tests;

public sealed class SampleAccountTests(DatabaseFixture database)
{
    private const string Computing = "Khoa học máy tính";
    private const string ArtificialIntelligence = "Trí tuệ nhân tạo và khoa học dữ liệu";
    private const string TakenLogin = "truongkhoa.ttnt";

    private sealed record Expected(string Login, string OldLogin, string Role, string RoleName,
        string Name, string? Faculty = null, string? Department = null, string? Portfolio = null);

    private static readonly Expected[] Standard =
    [
        new("superadmin", "superadmin", "SuperAdmin", "Super Admin", "Super Admin (mẫu)"),
        new("truongkhoa.khmt", "truongkhoa", "Dean", "Trưởng khoa", "Trưởng khoa KHMT (mẫu)", Computing),
        new("photruongkhoa.khmt", "photruongkhoa", "ViceDean", "Phó Trưởng khoa", "Phó Trưởng khoa KHMT (mẫu)", Computing, Portfolio: "training"),
        new("truongbomon.khmt", "truongbomon", "DepartmentHead", "Trưởng Bộ môn", "Trưởng Bộ môn KHMT (mẫu)", Computing, Department: "Công nghệ thông tin"),
        new("giangvien.khmt", "giangvien", "Lecturer", "Giảng viên", "Giảng viên KHMT (mẫu)", Computing),
        new("giaovu.khmt", "giaovu", "Secretary", "Giáo vụ Khoa", "Giáo vụ Khoa KHMT (mẫu)", Computing),
        new("adminit.khmt", "adminit", "Admin", "Admin IT", "Admin IT KHMT (mẫu)", Computing),
        new(TakenLogin, "truongkhoa-ai", "Dean", "Trưởng khoa", "Trưởng khoa TTNT (mẫu)", ArtificialIntelligence),
    ];

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    [Fact]
    public void Sample_logins_follow_the_standard_and_are_valid_account_usernames()
    {
        Assert.Equal(Standard.Select(sample => sample.Login), SampleAccounts.Logins);
        Assert.All(SampleAccounts.Logins, login =>
        {
            Assert.Matches(AccessAdministration.UsernamePattern(), login);
            Assert.Matches(@"\A(?:superadmin|[a-z]+\.(?:khmt|ttnt))\z", login);
        });
    }

    [Fact]
    public Task New_seed_and_reset_follow_the_standard() => WithDatabaseAsync(async (services, file) =>
    {
        await AccountsModule.SeedSamplesAsync(services, file, resetPasswords: false);
        var ids = await AssertStandardAsync(services, file);

        await AccountsModule.SeedSamplesAsync(services, file, resetPasswords: true);
        Assert.Equal(ids, await AssertStandardAsync(services, file));
    });

    [Fact]
    public Task Reset_migrates_legacy_samples_and_preserves_their_ids_and_the_real_account() => WithDatabaseAsync(async (services, file) =>
    {
        var ids = await AddLegacySamplesAsync(services);
        await AddRealAccountAsync(services, "real-lecturer");
        var before = await ReadAccessStateAsync(services, "real-lecturer");

        await AccountsModule.SeedSamplesAsync(services, file, resetPasswords: true);

        Assert.Equal(ids, await AssertStandardAsync(services, file));
        Assert.True(before == await ReadAccessStateAsync(services, "real-lecturer"), "The real account or its assignment changed.");
    });

    [Fact]
    public Task Taken_username_rolls_back_the_reset() => WithDatabaseAsync(async (services, file) =>
    {
        await AddLegacySamplesAsync(services);
        await AddRealAccountAsync(services, TakenLogin);
        var before = await ReadAccessStateAsync(services);
        const string originalFile = "Existing password file placeholder";
        await File.WriteAllTextAsync(file, originalFile, Cancel);

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => AccountsModule.SeedSamplesAsync(services, file, resetPasswords: true));

        Assert.Contains(TakenLogin, error.Message);
        Assert.True(before == await ReadAccessStateAsync(services), "Account or assignment data changed despite the collision.");
        Assert.True(originalFile == await File.ReadAllTextAsync(file, Cancel), "The existing password file changed.");
    });

    private async Task WithDatabaseAsync(Func<IServiceProvider, string, Task> test)
    {
        Assert.SkipUnless(database.IsAvailable, "Set FMS_TEST_DB to run the sample account tests.");
        await using var temporary = await database.CreateDatabaseAsync();
        await using var api = new ApiFactory(temporary.ConnectionString);
        var file = Path.Combine(Path.GetTempPath(), $"fms-samples-{Guid.NewGuid():N}.txt");
        try
        {
            await test(api.Services, file);
        }
        finally
        {
            File.Delete(file);
        }
    }

    private static async Task<Guid[]> AddLegacySamplesAsync(IServiceProvider services)
    {
        var faculties = await services.GetRequiredService<IFacultyDirectory>().ReadFacultiesAsync(null, Cancel);
        var facultyIds = faculties.ToDictionary(faculty => faculty.Name, faculty => faculty.Id);
        var ids = new List<Guid>();
        await using var connection = await services.GetRequiredService<NpgsqlDataSource>().OpenConnectionAsync(Cancel);
        await using var transaction = await connection.BeginTransactionAsync(Cancel);
        foreach (var sample in Standard)
        {
            var id = Guid.NewGuid();
            var account = new Account(id, sample.OldLogin, $"Legacy {sample.OldLogin}", null, null, sample.Role == "SuperAdmin", true);
            await AccountStore.InsertAccountAsync(connection, transaction, account, Cancel);
            var oldFaculty = sample.Role switch
            {
                "Secretary" => "Kinh tế số và thương mại điện tử",
                "Admin" => "Kĩ thuật máy tính và điện tử",
                _ => sample.Faculty,
            };
            if (oldFaculty is not null)
                await AccountStore.InsertAssignmentAsync(connection, transaction, id,
                    new(null, facultyIds[oldFaculty], sample.Role, sample.Department, sample.Portfolio), Cancel);
            if (sample.Role is "SuperAdmin" or "ViceDean")
                await AccountStore.InsertAssignmentAsync(connection, transaction, id,
                    new(null, facultyIds[ArtificialIntelligence], "Lecturer", null, null), Cancel);
            ids.Add(id);
        }
        await transaction.CommitAsync(Cancel);
        return [.. ids];
    }

    private static async Task AddRealAccountAsync(IServiceProvider services, string login)
    {
        var faculty = Assert.Single(await services.GetRequiredService<IFacultyDirectory>().ReadFacultiesAsync(null, Cancel),
            faculty => faculty.Name == Computing);
        var account = new Account(Guid.NewGuid(), login, "Real account", "real@example.test", null, false, false);
        var hasher = services.GetRequiredService<IPasswordHasher<Account>>();
        await services.GetRequiredService<AccountStore>().CreateAccountAsync(
            account with { PasswordHash = hasher.HashPassword(account, Guid.NewGuid().ToString("N")) },
            new(null, faculty.Id, "Lecturer", null, null), Cancel);
    }

    private static async Task<Guid[]> AssertStandardAsync(IServiceProvider services, string file)
    {
        var accounts = services.GetRequiredService<AccountStore>();
        var hasher = services.GetRequiredService<IPasswordHasher<Account>>();
        var ids = new List<Guid>();
        var lines = await File.ReadAllLinesAsync(file, Cancel);
        Assert.Equal(Standard.Length + 3, lines.Length);
        Assert.Equal("Tên đăng nhập | Mật khẩu | Vai trò | Khoa | Phạm vi", lines[1]);
        foreach (var (sample, index) in Standard.Select((sample, index) => (sample, index)))
        {
            var account = Assert.IsType<Account>(await accounts.FindLoginAsync(sample.Login, Cancel));
            Assert.True(account.IsSample);
            Assert.Equal(sample.Login, account.Username);
            Assert.Equal(sample.Name, account.Name);
            Assert.Equal(sample.Role == "SuperAdmin", account.IsSuperAdmin);
            var password = sample.Login + "123";
            Assert.Equal(PasswordVerificationResult.Success, hasher.VerifyHashedPassword(account, Assert.IsType<string>(account.PasswordHash), password));

            var session = Assert.IsType<AccountSession>(await accounts.FindSessionAsync(account.Id, null, Cancel));
            if (account.IsSuperAdmin)
                Assert.Empty(session.Assignments);
            else
            {
                var grant = Assert.Single(session.Assignments);
                Assert.Equal((sample.Role, sample.Faculty, sample.Department, sample.Portfolio),
                    (grant.Role, grant.FacultyName, grant.Department, grant.Portfolio));
            }

            var expectedLine = string.Join(" | ", sample.Login, password, sample.RoleName,
                sample.Faculty ?? "Toàn trường", sample.Department ?? sample.Portfolio ?? "");
            Assert.True(expectedLine == lines[index + 3], $"Password file row for {sample.Login} differs.");
            ids.Add(account.Id);
        }

        await using var count = services.GetRequiredService<NpgsqlDataSource>().CreateCommand("""
            SELECT count(*), count(a.id) FROM fms_access.users u
            LEFT JOIN fms_access.assignments a ON a.user_id=u.id WHERE u.is_sample
            """);
        await using var rows = await count.ExecuteReaderAsync(Cancel);
        Assert.True(await rows.ReadAsync(Cancel));
        Assert.Equal((8L, 7L), (rows.GetInt64(0), rows.GetInt64(1)));
        return [.. ids];
    }

    private static async Task<string> ReadAccessStateAsync(IServiceProvider services, string? login = null)
    {
        await using var command = services.GetRequiredService<NpgsqlDataSource>().CreateCommand("""
            SELECT jsonb_agg(jsonb_build_array(to_jsonb(u), to_jsonb(a)) ORDER BY u.id, a.id)::text
            FROM fms_access.users u LEFT JOIN fms_access.assignments a ON a.user_id=u.id
            WHERE @login IS NULL OR u.username=@login
            """);
        command.Parameters.AddWithValue("login", NpgsqlTypes.NpgsqlDbType.Text, (object?)login ?? DBNull.Value);
        return Assert.IsType<string>(await command.ExecuteScalarAsync(Cancel));
    }
}
