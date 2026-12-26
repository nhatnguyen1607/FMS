using Fms.Accounts.Data;
using Fms.Shared.Interfaces;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using static Fms.Shared.Http.ApiResponses;

namespace Fms.Accounts.Endpoints;

internal static class SchoolDataEndpoints
{
    internal static void MapSchoolData(this IEndpointRouteBuilder routes)
    {
        var api = routes.MapGroup("/api/v1/school-data").RequireAuthorization();

        api.MapGet("/", async (HttpContext http, DeliveryLog log, CancellationToken ct) =>
        {
            http.Response.Headers.CacheControl = "no-store";
            return IsAdmin(http) ? Results.Ok(await log.ReadAsync(ct)) : Forbidden();
        });

        api.MapPost("/receive", async (HttpContext http, ISchoolDataReceiver receiver) =>
        {
            if (!IsAppRequest(http)) return MissingHeader();
            if (!IsAdmin(http)) return Forbidden();
            return await receiver.TryReceiveAsync(GetActor(http)) switch
            {
                null => Error(409, "Một lần nạp khác đang chạy. Hãy chờ vài phút rồi tải lại trang."),
                { Received: null, Problems: [] } => Error(409, "Chưa có tệp nào trong thư mục dữ liệu, hoặc máy chủ chưa đặt thư mục này."),
                var outcome => Results.Ok(new { saved = outcome.Received is not null }),
            };
        });
    }

    private static bool IsAdmin(HttpContext http) => FmsAuthentication.GetSession(http).ActiveAssignment.Role == "Admin";
}
