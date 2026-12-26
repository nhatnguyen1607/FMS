using Fms.Shared.Http;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Metadata;
using static Fms.Shared.Http.ApiResponses;

namespace Fms.Files.Interfaces;

/// <summary>Reads the one PDF file of a form for a change and sends stored files back.</summary>
public static class PdfUpload
{
    /// <summary>A little more than the largest file, for the rest of the form.</summary>
    private const long LargestUpload = 21 * 1024 * 1024;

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
        return await change(new(file.FileName, content));
    }

    private static IResult MissingFile() => Error(400, "Hãy chọn một tệp PDF.");

    /// <summary>Has neither a file nor a problem when the form came without a file.</summary>
    private static async Task<(IFormFile? File, IResult? Problem)> ReadIfSentAsync(HttpContext http, CancellationToken ct)
    {
        if (!http.Request.HasFormContentType) return (null, MissingFile());
        try
        {
            var form = await http.Request.ReadFormAsync(ct);
            return form.Files switch
            {
                [] => (null, null),
                [{ Length: > 0 } file] => (file, null),
                _ => (null, MissingFile()),
            };
        }
        catch (BadHttpRequestException problem) when (problem.StatusCode == StatusCodes.Status413PayloadTooLarge)
        {
            return (null, Error(413, "Tệp lớn hơn 20 MB. Hãy giảm dung lượng rồi tải lại."));
        }
        catch (Exception problem) when (problem is BadHttpRequestException or InvalidDataException)
        {
            return (null, Error(400, "Không đọc được tệp. Hãy chọn lại tệp PDF."));
        }
    }

    public sealed class Limit : IRequestSizeLimitMetadata
    {
        public long? MaxRequestBodySize => LargestUpload;
    }
}
