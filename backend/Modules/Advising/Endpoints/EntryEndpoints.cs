using Fms.Advising.Data;
using Fms.Advising.Models;
using Fms.Files.Interfaces;
using Fms.Shared.Http;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using static Fms.Advising.Endpoints.AdvisingEndpoints;
using static Fms.Shared.Http.ApiResponses;

namespace Fms.Advising.Endpoints;

internal static class EntryEndpoints
{
    private static readonly string[] Columns =
        ["Lớp", "Loại", "Ngày", "Mã sinh viên", "Sinh viên", "Nội dung", "Hướng xử lý", "Người ghi", "Có biên bản"];

    internal static void MapEntries(this RouteGroupBuilder api)
    {
        api.MapGet("/entries", (HttpContext http, EntryReader store, CancellationToken ct) =>
            ReadAsync(http, AdvisingRules.Allowed, async scope => EntryFilter.Read(http.Request.Query) is { } filter
                ? Results.Ok(await store.ListAsync(scope, filter, ct)) : BadFilter()));
        api.MapGet("/entries/{id:guid}", (HttpContext http, Guid id, EntryReader store, CancellationToken ct) =>
            ReadAsync(http, AdvisingRules.Allowed, async scope => Detail(await store.DetailAsync(scope, id, ct))));
        api.MapGet("/entries/{id:guid}/file", (HttpContext http, Guid id, EntryReader store, CancellationToken ct) =>
            ReadAsync(http, AdvisingRules.Allowed, async scope => await store.OpenAsync(scope, id, ct) is { } file
                ? await PdfUpload.SendAsync(http, file, EntryChanges.Table, id) : Answer(Refusal.Missing)));
        api.MapGet("/entries/export", (HttpContext http, EntryReader store, CancellationToken ct) =>
            ReadAsync(http, AdvisingRules.Export, async scope => EntryFilter.Read(http.Request.Query) is { } filter
                ? await ExcelExport.DownloadAsync(http, "so-tay-co-van.xlsx", "Sổ tay cố vấn", Columns,
                    await store.ExportAsync(scope, filter, ct)) : BadFilter()));
        api.MapPost("/entries", (HttpContext http, EntryChanges changes, CancellationToken ct) =>
            WriteAsync(http, scope => PdfUpload.WithFileIfSentAsync(http, async file =>
                AnswerNew(await changes.CreateAsync(new(http.Request.Form), file, scope, GetActor(http), ct)), ct)))
            .WithMetadata(new PdfUpload.AnySize());
        api.MapPut("/entries/{id:guid}", (HttpContext http, Guid id, EntryChanges changes, CancellationToken ct) =>
            WriteAsync(http, scope => PdfUpload.WithFileIfSentAsync(http, async file =>
                Answer(await changes.EditAsync(id, new(http.Request.Form), file, scope, GetActor(http), ct)), ct)))
            .WithMetadata(new PdfUpload.AnySize());
    }
}
