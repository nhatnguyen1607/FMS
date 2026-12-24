using Fms.Accounts.Data;
using Fms.Accounts.Models;
using Fms.Faculties.Interfaces;
using Microsoft.AspNetCore.Identity;
using Npgsql;

namespace Fms.Accounts.Services;

internal static class SampleAccounts
{
    private const string Computing = "Khoa học máy tính";
    private const string ArtificialIntelligence = "Trí tuệ nhân tạo và khoa học dữ liệu";

    private sealed record Sample(string Login, string OldLogin, string Role, string? Faculty = null,
        string? Department = null, string? Portfolio = null)
    {
        internal string Name => Faculty is null
            ? $"{RoleNames.DisplayName(Role)} (mẫu)"
            : $"{RoleNames.DisplayName(Role)} {Login.Split('.')[1].ToUpperInvariant()} (mẫu)";
    }

    private static readonly Sample[] Samples =
    [
        new("superadmin", "superadmin", "SuperAdmin"),
        new("truongkhoa.khmt", "truongkhoa", "Dean", Computing),
        new("photruongkhoa.khmt", "photruongkhoa", "ViceDean", Computing, Portfolio: "training"),
        new("truongbomon.khmt", "truongbomon", "DepartmentHead", Computing, Department: "Công nghệ thông tin"),
        new("giangvien.khmt", "giangvien", "Lecturer", Computing),
        new("giaovu.khmt", "giaovu", "Secretary", Computing),
        new("adminit.khmt", "adminit", "Admin", Computing),
        new("truongkhoa.ttnt", "truongkhoa-ai", "Dean", ArtificialIntelligence),
    ];

    internal static IEnumerable<string> Logins => Samples.Select(sample => sample.Login);

    internal static async Task SeedAsync(NpgsqlDataSource database, IPasswordHasher<Account> hasher, IFacultyDirectory faculties, string file, bool resetPasswords)
    {
        var facultyIds = (await faculties.ReadFacultiesAsync(null, CancellationToken.None))
            .ToDictionary(faculty => faculty.Name, faculty => faculty.Id, StringComparer.Ordinal);
        await using var connection = await database.OpenConnectionAsync();
        await using var transaction = await connection.BeginTransactionAsync();
        await using var scope = new NpgsqlCommand("SELECT pg_advisory_xact_lock(48011957)", connection, transaction);
        await scope.ExecuteNonQueryAsync();
        var lines = new List<string> { "Tài khoản mẫu FMS · môi trường Development", "Tên đăng nhập | Mật khẩu | Vai trò | Khoa | Phạm vi", "" };

        foreach (var sample in Samples)
        {
            var id = await FindSampleAsync(connection, transaction, sample, resetPasswords);
            var password = sample.Login + "123";
            var account = new Account(id, sample.Login, sample.Name, null, null, sample.Role == "SuperAdmin", true);
            account = account with { PasswordHash = hasher.HashPassword(account, password) };
            try
            {
                if (resetPasswords)
                    await UpdateSampleAsync(connection, transaction, account);
                else
                    await AccountStore.InsertAccountAsync(connection, transaction, account, CancellationToken.None);
            }
            catch (PostgresException ex) when (ex.SqlState == PostgresErrorCodes.UniqueViolation && ex.ConstraintName == "users_username_key")
            {
                throw new InvalidOperationException($"Tên đăng nhập {sample.Login} đã được sử dụng.", ex);
            }

            if (sample.Faculty is not null)
            {
                if (!facultyIds.TryGetValue(sample.Faculty, out var facultyId) ||
                    !await faculties.LockFacultyForAssignmentAsync(facultyId, transaction, CancellationToken.None))
                    throw new InvalidOperationException($"Thiếu Khoa {sample.Faculty} để tạo dữ liệu mẫu.");
                await AccountStore.InsertAssignmentAsync(connection, transaction, account.Id,
                    new(null, facultyId, sample.Role, sample.Department, sample.Portfolio), CancellationToken.None);
            }

            lines.Add(string.Join(" | ", sample.Login, password, RoleNames.DisplayName(sample.Role),
                sample.Faculty ?? "Toàn trường", sample.Department ?? sample.Portfolio ?? ""));
        }

        var path = Path.GetFullPath(file);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        if (!resetPasswords && File.Exists(path)) throw new IOException($"File mật khẩu đã tồn tại: {path}");
        var pendingFile = $"{path}.{Guid.NewGuid():N}.tmp";
        try
        {
            await File.WriteAllLinesAsync(pendingFile, lines);
            await transaction.CommitAsync();
            File.Move(pendingFile, path, overwrite: resetPasswords);
        }
        finally
        {
            File.Delete(pendingFile);
        }
        Console.WriteLine($"{(resetPasswords ? "Đã cập nhật" : "Đã tạo")} {Samples.Length} tài khoản mẫu. File mật khẩu: {path}");
    }

    private static async Task<Guid> FindSampleAsync(NpgsqlConnection connection, NpgsqlTransaction transaction, Sample sample, bool resetPasswords)
    {
        await using var command = new NpgsqlCommand("""
            SELECT id, is_sample FROM fms_access.users
            WHERE username=@login OR (username=@old AND is_sample)
            FOR UPDATE
            """, connection, transaction);
        command.Parameters.AddWithValue("login", sample.Login);
        command.Parameters.AddWithValue("old", sample.OldLogin);
        await using var reader = await command.ExecuteReaderAsync();
        Guid? id = null;
        while (await reader.ReadAsync())
        {
            if (!resetPasswords || !reader.GetBoolean(1))
                throw new InvalidOperationException($"Tên đăng nhập {sample.Login} đã được sử dụng.");
            if (id is not null)
                throw new InvalidOperationException($"Có hai tài khoản mẫu cho {sample.Login}.");
            id = reader.GetGuid(0);
        }

        return resetPasswords ? id ?? throw new InvalidOperationException($"Không tìm thấy tài khoản mẫu {sample.Login}.") : Guid.NewGuid();
    }

    private static async Task UpdateSampleAsync(NpgsqlConnection connection, NpgsqlTransaction transaction, Account account)
    {
        await using var update = new NpgsqlCommand("""
            UPDATE fms_access.users SET username=@username,name=@name,password_hash=@hash,is_super_admin=@super
            WHERE id=@id AND is_sample
            """, connection, transaction);
        update.Parameters.AddWithValue("id", account.Id);
        update.Parameters.AddWithValue("username", account.Username);
        update.Parameters.AddWithValue("name", account.Name);
        update.Parameters.AddWithValue("hash", account.PasswordHash!);
        update.Parameters.AddWithValue("super", account.IsSuperAdmin);
        if (await update.ExecuteNonQueryAsync() != 1)
            throw new InvalidOperationException($"Không tìm thấy tài khoản mẫu {account.Username}.");

        await using var clear = new NpgsqlCommand("DELETE FROM fms_access.assignments WHERE user_id=@id", connection, transaction);
        clear.Parameters.AddWithValue("id", account.Id);
        await clear.ExecuteNonQueryAsync();
    }
}
