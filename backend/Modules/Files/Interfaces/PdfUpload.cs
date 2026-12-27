using Fms.Shared.Http;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Http.Metadata;
using Microsoft.Extensions.DependencyInjection;
using static Fms.Shared.Http.ApiResponses;

namespace Fms.Files.Interfaces;

/// <summary>Reads the one PDF file of a form for a change and sends stored files back.</summary>
public static class PdfUpload
{
    // ClamAV's 2 GB ceiling plus 1 MB for the other fields and multipart framing.
    internal const long MaxFormBytes = (2048L + 1) * 1024 * 1024;

    /// <summary>The form is written to the temporary folder while it arrives, so its length does not cost memory.</summary>
    private static readonly FormOptions UploadOptions = new() { MultipartBodyLengthLimit = MaxFormBytes };

    /// <summary>Records who took the file and from which record, then sends it.</summary>
    public static async Task<IResult> SendAsync(HttpContext http, StoredFile file, string recordType, Guid recordId)
    {
        try
        {
            await AccessHistory.RecordAsync(http, new(GetActor(http), "file.downloaded", "files", file.Id ?? recordId, null,
                new { recordType, recordId }));
        }
        catch
        {
            await file.Content.DisposeAsync();
            throw;
        }
        http.Response.Headers.XContentTypeOptions = "nosniff";
        return Results.File(file.Content, file.ContentType, file.Name);
    }

    /// <summary>Runs the change with the file of the form, or answers what is wrong with the form.</summary>
    public static Task<IResult> WithFileAsync(HttpContext http, Func<UploadedFile, Task<IResult>> change, CancellationToken ct) =>
        WithFileIfSentAsync(http, file => file is null ? Task.FromResult(MissingFile()) : change(file), ct);

    /// <summary>The same for a form that may come without a file. The change then gets null.</summary>
    public static async Task<IResult> WithFileIfSentAsync(HttpContext http, Func<UploadedFile?, Task<IResult>> change, CancellationToken ct)
    {
        var (file, problem) = await ReadIfSentAsync(http, ct);
        if (problem is not null) return problem;
        if (file is null) return await change(null);
        await using var content = file.OpenReadStream();
        if (await ScanAsync(http, content, ct) is { } refusal) return refusal;
        try
        {
            return await change(new(file.FileName, content));
        }
        catch (FileRefusedException error)
        {
            return Error(400, error.Message);
        }
    }

    /// <summary>Runs before the change, because a long scan must not hold the rows that the change locks.</summary>
    private static async Task<IResult?> ScanAsync(HttpContext http, Stream content, CancellationToken ct) =>
        await http.RequestServices.GetRequiredService<IVirusScanner>().ScanAsync(content, ct) switch
        {
            ScanResult.Clean => null,
            ScanResult.Infected => Error(400, "Tệp có mã độc nên FMS không nhận. Hãy quét máy tính của bạn rồi chọn tệp khác."),
            ScanResult.TooLarge => TooLarge(),
            _ => Error(503, "FMS chưa quét được mã độc nên chưa nhận tệp. Hãy thử lại sau ít phút hoặc báo Admin IT."),
        };

    private static IResult TooLarge() => Error(413, "Tệp quá lớn nên không quét được mã độc và FMS không nhận. Hãy giảm dung lượng hoặc báo Admin IT.");

    private static IResult MissingFile() => Error(400, "Hãy chọn một tệp PDF.");

    /// <summary>Has neither a file nor a problem when the form came without a file.</summary>
    private static async Task<(IFormFile? File, IResult? Problem)> ReadIfSentAsync(HttpContext http, CancellationToken ct)
    {
        if (http.Request.ContentLength > MaxFormBytes) return (null, TooLarge());
        if (!http.Request.HasFormContentType) return (null, MissingFile());
        try
        {
            var form = await http.Request.ReadFormAsync(UploadOptions, ct);
            return form.Files switch
            {
                [] => (null, null),
                [{ Length: > 0 } file] => (file, null),
                _ => (null, MissingFile()),
            };
        }
        catch (BadHttpRequestException problem) when (problem.StatusCode == 413)
        {
            return (null, TooLarge());
        }
        catch (Exception problem) when (problem is BadHttpRequestException or InvalidDataException)
        {
            return (null, Error(400, "Không đọc được tệp. Hãy chọn lại tệp PDF."));
        }
    }

    /// <summary>Lets a request with a file be longer than the server accepts elsewhere.</summary>
    public sealed class AnySize : IRequestSizeLimitMetadata
    {
        public long? MaxRequestBodySize => MaxFormBytes;
    }
}
