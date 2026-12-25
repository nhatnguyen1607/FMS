using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Metadata;
using static Fms.Shared.Http.ApiResponses;

namespace Fms.Files.Interfaces;

/// <summary>Reads the one PDF file of a form and sends stored files back.</summary>
public static class PdfUpload
{
    /// <summary>A little more than the largest file, for the rest of the form.</summary>
    private const long LargestUpload = 21 * 1024 * 1024;

    public static IResult Send(HttpContext http, StoredFile file)
    {
        http.Response.Headers.XContentTypeOptions = "nosniff";
        return Results.File(file.Content, file.ContentType, file.Name);
    }

    /// <summary>Has either the file or the answer that says what is wrong.</summary>
    public static async Task<(IFormFile? File, IResult? Problem)> ReadAsync(HttpContext http, CancellationToken ct)
    {
        var (file, problem) = await ReadIfSentAsync(http, ct);
        return file is null ? (null, problem ?? Error(400, "Hãy chọn một tệp PDF.")) : (file, null);
    }

    /// <summary>Has neither a file nor a problem when the form came without a file.</summary>
    public static async Task<(IFormFile? File, IResult? Problem)> ReadIfSentAsync(HttpContext http, CancellationToken ct)
    {
        if (!http.Request.HasFormContentType) return (null, Error(400, "Hãy chọn một tệp PDF."));
        try
        {
            var form = await http.Request.ReadFormAsync(ct);
            return form.Files switch
            {
                [] => (null, null),
                [{ Length: > 0 } file] => (file, null),
                _ => (null, Error(400, "Hãy chọn một tệp PDF.")),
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
