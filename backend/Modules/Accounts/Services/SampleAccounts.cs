using Fms.Accounts.Data;
using Fms.Accounts.Models;
using Fms.Faculties.Interfaces;
using Microsoft.AspNetCore.Identity;
using Npgsql;

namespace Fms.Accounts.Services;

internal static class SampleAccounts
{
    internal static async Task SeedAsync(NpgsqlDataSource database, IPasswordHasher<Account> hasher, IFacultyDirectory faculties, string file, bool resetPasswords)
    {
        var samples = new (string Login, string Name, string Role, string? Faculty, string? Department, string? Portfolio)[]
        {
            ("superadmin", "Quản trị toàn trường", "SuperAdmin", null, null, null),
            ("truongkhoa", "Trưởng khoa mẫu", "Dean", "Khoa học máy tính", null, null),
            ("photruongkhoa", "Phó Trưởng khoa mẫu", "ViceDean", "Khoa học máy tính", null, "training"),
            ("truongbomon", "Trưởng Bộ môn mẫu", "DepartmentHead", "Khoa học máy tính", "Công nghệ thông tin", null),
            ("giangvien", "Giảng viên mẫu", "Lecturer", "Khoa học máy tính", null, null),
            ("giaovu", "Giáo vụ mẫu", "Secretary", "Kinh tế số và thương mại điện tử", null, null),
            ("adminit", "Quản trị kỹ thuật mẫu", "Admin", "Kĩ thuật máy tính và điện tử", null, null),
            ("truongkhoa-ai", "Trưởng khoa AI mẫu", "Dean", "Trí tuệ nhân tạo và khoa học dữ liệu", null, null),
        };

        var facultyIds = resetPasswords ? null : (await faculties.ReadFacultiesAsync(null, CancellationToken.None))
            .ToDictionary(faculty => faculty.Name, faculty => faculty.Id, StringComparer.Ordinal);
        await using var connection = await database.OpenConnectionAsync();
        await using var transaction = await connection.BeginTransactionAsync();
        await using var scope = new NpgsqlCommand("SELECT pg_advisory_xact_lock(48011957)", connection, transaction);
        await scope.ExecuteNonQueryAsync();
        await using var exists = new NpgsqlCommand("SELECT EXISTS (SELECT 1 FROM fms_access.users WHERE username = ANY(@logins))", connection, transaction);
        exists.Parameters.AddWithValue("logins", samples.Select(item => item.Login).ToArray());
        if (!resetPasswords && await exists.ExecuteScalarAsync() is true) throw new InvalidOperationException("Đã có tài khoản mẫu hoặc trùng tên đăng nhập. Giữ lại mật khẩu đã xuất trong lần tạo trước.");
        var lines = new List<string> { "Tài khoản mẫu FMS · môi trường Development", "Tên đăng nhập | Mật khẩu | Vai trò | Khoa", "" };

        foreach (var sample in samples)
        {
            var password = sample.Login + "123";
            var account = new Account(Guid.NewGuid(), sample.Login, sample.Name, null, null, sample.Role == "SuperAdmin", true);
            if (resetPasswords)
            {
                await using var update = new NpgsqlCommand("UPDATE fms_access.users SET password_hash=@hash WHERE username=@username AND is_sample", connection, transaction);
                update.Parameters.AddWithValue("hash", hasher.HashPassword(account, password));
                update.Parameters.AddWithValue("username", sample.Login);
                if (await update.ExecuteNonQueryAsync() != 1) throw new InvalidOperationException($"Không tìm thấy tài khoản mẫu {sample.Login}.");
                lines.Add($"{sample.Login} | {password} | {sample.Role} | {sample.Faculty ?? "Toàn trường"}");
                continue;
            }
            await AccountStore.InsertAccountAsync(connection, transaction, account with { PasswordHash = hasher.HashPassword(account, password) }, CancellationToken.None);
            if (sample.Faculty is not null)
            {
                if (!facultyIds!.TryGetValue(sample.Faculty, out var facultyId) ||
                    !await faculties.LockFacultyForAssignmentAsync(facultyId, transaction, CancellationToken.None))
                    throw new InvalidOperationException($"Thiếu Khoa {sample.Faculty} để tạo dữ liệu mẫu.");
                await AccountStore.InsertAssignmentAsync(connection, transaction, account.Id,
                    new(null, facultyId, sample.Role, sample.Department, sample.Portfolio), CancellationToken.None);
            }
            lines.Add($"{sample.Login} | {password} | {sample.Role} | {sample.Faculty ?? "Toàn trường"}");
        }

        var path = Path.GetFullPath(file);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        if (!resetPasswords && File.Exists(path)) throw new IOException($"File mật khẩu đã tồn tại: {path}");
        var pendingFile = $"{path}.{Guid.NewGuid():N}.tmp";
        await File.WriteAllLinesAsync(pendingFile, lines);
        await transaction.CommitAsync();
        File.Move(pendingFile, path, overwrite: resetPasswords);
        Console.WriteLine($"{(resetPasswords ? "Đã đổi mật khẩu" : "Đã tạo")} {samples.Length} tài khoản mẫu. File mật khẩu: {path}");
    }
}
