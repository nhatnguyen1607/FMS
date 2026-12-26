using System.Text;
using Fms.Files.Interfaces;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Npgsql;

namespace Fms.Files.Data;

/// <summary>
/// Writes the content to the folder in <c>Files:Folder</c>. A stored name is made here and never contains anything the person sent.
/// </summary>
internal sealed class FileStore(NpgsqlDataSource database, IConfiguration configuration, IHostEnvironment environment) : IFileStore
{
    internal const int LargestSize = 20 * 1024 * 1024;
    private const int LongestName = 255;
    private const int TailLength = 1024;
    private const string PdfType = "application/pdf";

    public async Task<NewFile> SaveAsync(NpgsqlConnection connection, NpgsqlTransaction transaction, UploadedFile file, Guid uploaderId,
        CancellationToken ct)
    {
        var name = CleanName(file.Name);
        await CheckPdfAsync(file.Content, ct);
        var folder = FindFolder() ?? throw new FileRefusedException("FMS chưa được cấu hình nơi lưu tệp. Hãy báo Admin IT.");
        Directory.CreateDirectory(folder);

        var key = $"{Guid.NewGuid():N}.pdf";
        var path = Path.Combine(folder, key);
        try
        {
            await using (var target = new FileStream(path, FileMode.CreateNew, FileAccess.Write))
            {
                file.Content.Position = 0;
                await file.Content.CopyToAsync(target, ct);
            }
            return new(await AddRowAsync(connection, transaction, name, file.Content.Length, key, uploaderId, ct), path);
        }
        catch
        {
            File.Delete(path);
            throw;
        }
    }

    public async Task<StoredFile?> OpenAsync(Guid id, CancellationToken ct)
    {
        await using var command = database.CreateCommand("SELECT file_name,content_type,storage_key FROM files WHERE id=@id");
        command.Parameters.AddWithValue("id", id);
        await using var reader = await command.ExecuteReaderAsync(ct);
        if (!await reader.ReadAsync(ct) || FindFolder() is not { } folder) return null;
        var path = Path.Combine(folder, reader.GetString(2));
        return File.Exists(path) ? new(id, reader.GetString(0), reader.GetString(1), File.OpenRead(path)) : null;
    }

    private string? FindFolder() =>
        string.IsNullOrWhiteSpace(configuration["Files:Folder"])
            ? null
            : Path.GetFullPath(configuration["Files:Folder"]!, environment.ContentRootPath);

    /// <summary>Browsers may send a whole path. Only the last part is kept, without characters that cannot be shown.</summary>
    private static string CleanName(string sent)
    {
        var name = new string([.. sent[(sent.LastIndexOfAny(['/', '\\']) + 1)..].Where(character => !char.IsControl(character))]).Trim();
        if (!name.EndsWith(".pdf", StringComparison.OrdinalIgnoreCase)) throw new FileRefusedException("Chỉ nhận tệp PDF.");
        if (name.Length > LongestName) throw new FileRefusedException($"Tên tệp dài tối đa {LongestName} ký tự.");
        return name;
    }

    /// <summary>Looks at the content, because the name and the type that a browser sends prove nothing.</summary>
    private static async Task CheckPdfAsync(Stream content, CancellationToken ct)
    {
        if (content.Length > LargestSize) throw new FileRefusedException("Tệp lớn hơn 20 MB. Hãy giảm dung lượng rồi tải lại.");
        var head = await ReadPartAsync(content, 0, 5, ct);
        var tail = await ReadPartAsync(content, Math.Max(0, content.Length - TailLength), TailLength, ct);
        if (head != "%PDF-" || !tail.Contains("%%EOF"))
            throw new FileRefusedException("Nội dung tệp không phải PDF hoặc tệp bị hỏng.");
    }

    private static async Task<string> ReadPartAsync(Stream content, long start, int length, CancellationToken ct)
    {
        content.Position = start;
        var bytes = new byte[length];
        var read = await content.ReadAtLeastAsync(bytes, length, throwOnEndOfStream: false, ct);
        return Encoding.Latin1.GetString(bytes, 0, read);
    }

    private static async Task<Guid> AddRowAsync(NpgsqlConnection connection, NpgsqlTransaction transaction, string name, long size,
        string key, Guid uploaderId, CancellationToken ct)
    {
        await using var command = new NpgsqlCommand("""
            INSERT INTO files (file_name, content_type, size_bytes, storage_key, uploaded_by)
            VALUES (@name, @type, @size, @key, @uploader) RETURNING id
            """, connection, transaction);
        command.Parameters.AddWithValue("name", name);
        command.Parameters.AddWithValue("type", PdfType);
        command.Parameters.AddWithValue("size", size);
        command.Parameters.AddWithValue("key", key);
        command.Parameters.AddWithValue("uploader", uploaderId);
        return (Guid)(await command.ExecuteScalarAsync(ct))!;
    }
}
