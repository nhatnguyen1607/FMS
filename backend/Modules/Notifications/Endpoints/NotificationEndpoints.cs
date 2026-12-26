using Fms.Notifications.Data;
using Fms.Shared.Interfaces;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using static Fms.Shared.Http.ApiResponses;
using static Fms.Shared.Http.QueryValues;

namespace Fms.Notifications.Endpoints;

internal static class NotificationEndpoints
{
    internal static void MapNotificationEndpoints(this IEndpointRouteBuilder routes)
    {
        var api = routes.MapGroup("/api/v1/notifications").RequireAuthorization();
        api.MapGet("", ListAsync);
        api.MapGet("/unread-count", async (HttpContext http, NotificationReader reader, CancellationToken ct) =>
        {
            http.Response.Headers.CacheControl = "no-store";
            return Results.Ok(new { unread = await reader.CountUnreadAsync(CurrentUser(http), ct) });
        });
        api.MapPost("/{id:guid}/read", async (Guid id, HttpContext http, NotificationReadStore store, CancellationToken ct) =>
        {
            if (!IsAppRequest(http)) return MissingHeader();
            return await store.ReadAsync(CurrentUser(http), id, ct)
                ? Results.NoContent() : Error(404, "Không tìm thấy thông báo.");
        });
        api.MapPost("/read-all", async (HttpContext http, NotificationReadStore store, CancellationToken ct) =>
        {
            if (!IsAppRequest(http)) return MissingHeader();
            await store.ReadAllAsync(CurrentUser(http), ct);
            return Results.NoContent();
        });
    }

    private static async Task<IResult> ListAsync(string? state, string? page, string? pageSize,
        HttpContext http, NotificationReader reader, CancellationToken ct)
    {
        http.Response.Headers.CacheControl = "no-store";
        if (NullIfEmpty(state) is not (null or "unread") ||
            !TryReadPage(page, out var number) || !TryReadPageSize(pageSize, out var size))
            return Error(400, "Bộ lọc hoặc số trang không hợp lệ.");
        return Results.Ok(await reader.FindAsync(CurrentUser(http), state == "unread", number, size, ct));
    }

    private static ICurrentUser CurrentUser(HttpContext http) => http.Features.Get<ICurrentUser>()!;
}
