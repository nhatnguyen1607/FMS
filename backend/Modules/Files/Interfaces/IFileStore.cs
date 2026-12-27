using Fms.Shared.Infrastructure;
using Npgsql;

namespace Fms.Files.Interfaces;

/// <summary>Keeps uploaded PDF files. The caller decides who may upload or read a file.</summary>
public interface IFileStore
{
    /// <summary>Write the scanned content before starting the change. Dispose after the change, calling Keep on success.</summary>
    Task<NewFile> PrepareAsync(UploadedFile file, CancellationToken ct);

    /// <summary>Returns null when there is no such file or its content is gone. The caller disposes the stream.</summary>
    Task<StoredFile?> OpenAsync(Guid id, CancellationToken ct);
}

/// <summary>
/// The content can be read from the start and has a known length. Only <see cref="PdfUpload"/> makes one, after the virus scan,
/// so no module can store a file that was not scanned.
/// </summary>
public sealed class UploadedFile
{
    internal UploadedFile(string name, Stream content) => (Name, Content) = (name, content);

    public string Name { get; }
    public Stream Content { get; }
}

/// <summary>Without an id the history of a download does not tell the name of the file.</summary>
public sealed record StoredFile(Guid? Id, string Name, string ContentType, Stream Content);

public sealed class NewFile : IAsyncDisposable
{
    private readonly NpgsqlDataSource database;
    private readonly string path;
    private readonly string name;
    private readonly long size;
    private string? transactionId;
    private bool kept;

    internal NewFile(NpgsqlDataSource database, string path, string name, long size) =>
        (this.database, this.path, this.name, this.size) = (database, path, name, size);

    public Guid Id { get; } = Guid.NewGuid();

    public async Task AddRowAsync(Change change)
    {
        await using var command = change.CreateCommand("""
            INSERT INTO files (id, file_name, content_type, size_bytes, storage_key, uploaded_by)
            VALUES (@id, @name, @type, @size, @key, @uploader) RETURNING pg_current_xact_id()::text
            """);
        command.Parameters.AddWithValue("id", Id);
        command.Parameters.AddWithValue("name", name);
        command.Parameters.AddWithValue("type", "application/pdf");
        command.Parameters.AddWithValue("size", size);
        command.Parameters.AddWithValue("key", Path.GetFileName(path));
        command.Parameters.AddWithValue("uploader", change.ActorId);
        transactionId = (string)(await command.ExecuteScalarAsync(change.Ct))!;
    }

    public void Keep() => kept = true;

    public async ValueTask DisposeAsync()
    {
        if (kept) return;
        if (transactionId is not null)
        {
            // COMMIT may have reached PostgreSQL even if the caller lost the reply.
            await using var status = database.CreateCommand("SELECT pg_xact_status(CAST(@id AS xid8))");
            status.Parameters.AddWithValue("id", transactionId);
            if (await status.ExecuteScalarAsync() is not "aborted") return;
        }
        File.Delete(path);
    }
}

/// <summary>The message says what is wrong with the file and can be shown to the person who sent it.</summary>
internal sealed class FileRefusedException(string message) : Exception(message);
