using Fms.Accounts.Data;
using Fms.Accounts.Models;
using Fms.Faculties;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using NpgsqlTypes;

namespace Fms.Accounts.Services;

internal static class SampleAccounts
{
    private const string Computing = "Khoa học máy tính";
    private const string ArtificialIntelligence = "Trí tuệ nhân tạo và khoa học dữ liệu";
    private const string LecturerCode = "giangvien.khmt";

    internal sealed record Option(string Code, string Name);

    private sealed record Sample(string Code, string Role, string? Faculty = null, string? Portfolio = null)
    {
        internal string Name => Faculty is null
            ? $"{RoleNames.DisplayName(Role)} (mẫu)"
            : $"{RoleNames.DisplayName(Role)} {Code.Split('.')[1].ToUpperInvariant()} (mẫu)";
    }

    private static readonly Sample[] Samples =
    [
        new("adminit", "Admin"),
        new("truongkhoa.khmt", "Dean", Computing),
        new("photruongkhoa.khmt", "ViceDean", Computing, "training"),
        new("truongbomon.khmt", "DepartmentHead", Computing),
        new(LecturerCode, "Lecturer", Computing),
        new("giaovu.khmt", "Secretary", Computing),
        new("truongkhoa.ttnt", "Dean", ArtificialIntelligence),
    ];

    internal static Option[] Options() => Samples.Select(sample => new Option(sample.Code, sample.Name)).ToArray();

    internal static bool Enabled(bool development, bool flag, string? connectionString) =>
        development && flag && !string.IsNullOrWhiteSpace(connectionString) &&
        new NpgsqlConnectionStringBuilder(connectionString).Host?.ToLowerInvariant() is "localhost" or "127.0.0.1" or "::1";

    internal static async Task SeedAsync(IServiceProvider services)
    {
        var database = services.GetRequiredService<NpgsqlDataSource>();
        var faculties = new Dictionary<string, Guid>(StringComparer.Ordinal);
        await using (var find = database.CreateCommand("SELECT id,name FROM faculties WHERE name IN (@computing,@ai)"))
        {
            find.Parameters.AddWithValue("computing", Computing);
            find.Parameters.AddWithValue("ai", ArtificialIntelligence);
            await using var reader = await find.ExecuteReaderAsync();
            while (await reader.ReadAsync())
                faculties.Add(reader.GetString(1), reader.GetGuid(0));
        }

        Guid? sampleDepartment = faculties.TryGetValue(Computing, out var computing)
            ? await FacultiesModule.EnsureSampleDepartmentAsync(services, computing)
            : null;

        await using var connection = await database.OpenConnectionAsync();
        await using var transaction = await connection.BeginTransactionAsync();
        foreach (var sample in Samples)
        {
            Guid? facultyId = null;
            if (sample.Faculty is not null)
            {
                if (!faculties.TryGetValue(sample.Faculty, out var faculty)) continue;
                facultyId = faculty;
            }
            var departmentId = sample.Role == "DepartmentHead" ? sampleDepartment : null;
            var membership = sample.Code == LecturerCode ? sampleDepartment : departmentId;
            await using var command = new NpgsqlCommand("""
                WITH added AS (
                    INSERT INTO users (staff_code, full_name, department_id) VALUES (@code, @name, @membership)
                    ON CONFLICT (staff_code) DO NOTHING RETURNING id
                )
                INSERT INTO assignments (user_id, role, faculty_id, department_id, portfolio)
                SELECT id,@role,@faculty,@department,@portfolio FROM added
                """, connection, transaction);
            command.Parameters.AddWithValue("code", sample.Code);
            command.Parameters.AddWithValue("name", sample.Name);
            command.Parameters.AddWithValue("membership", NpgsqlDbType.Uuid, (object?)membership ?? DBNull.Value);
            AccountStore.SetGrantParameters(command, sample.Role, facultyId, departmentId, sample.Portfolio);
            await command.ExecuteNonQueryAsync();
        }
        if (sampleDepartment is Guid lecturerDepartment)
        {
            await using var command = new NpgsqlCommand("""
                UPDATE users SET department_id=@department WHERE staff_code=@code AND department_id IS NULL
                """, connection, transaction);
            command.Parameters.AddWithValue("department", lecturerDepartment);
            command.Parameters.AddWithValue("code", LecturerCode);
            await command.ExecuteNonQueryAsync();
        }
        await transaction.CommitAsync();
    }
}
