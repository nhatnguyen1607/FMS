using Npgsql;

namespace Fms.Files.Interfaces;

/// <summary>Keeps uploaded PDF files. The caller decides who may upload or read a file.</summary>
public interface IFileStore
{
    /// <summary>
    /// Stores the content and adds its row inside the caller's transaction. Call <see cref="NewFile.Keep"/> after the commit,
    /// otherwise disposing deletes the content again. Throws <see cref="FileRefusedException"/> when the file is not accepted.
    /// </summary>
    Task<NewFile> SaveAsync(NpgsqlConnection connection, NpgsqlTransaction transaction, UploadedFile file, Guid uploaderId,
        CancellationToken ct);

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

public sealed class NewFile(Guid id, string path) : IDisposable
{
    private bool kept;

    public Guid Id => id;

    public void Keep() => kept = true;

    public void Dispose()
    {
        if (!kept) File.Delete(path);
    }
}

/// <summary>The message says what is wrong with the file and can be shown to the person who sent it.</summary>
public sealed class FileRefusedException(string message) : Exception(message);
