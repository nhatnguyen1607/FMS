using System.Net;
using Fms.Shared.Interfaces;
using Microsoft.AspNetCore.Http;

namespace Fms.Shared.Http;

public static class ApiResponses
{
    public static bool IsAppRequest(HttpContext http) => http.Request.Headers["X-FMS-Request"] == "1";
    public static IResult Error(int status, string message) => Results.Problem(message, statusCode: status);
    public static IResult Detail(object? value) => value is null ? Answer(Refusal.Missing) : Results.Ok(value);
    public static IResult BadFilter() => Error(400, "Bộ lọc không hợp lệ.");
    public static IResult MissingHeader() => Error(400, "Yêu cầu không hợp lệ. Hãy tải lại trang và thử lại.");
    public static IResult Forbidden() => Error(403, "Bạn không có quyền thực hiện thao tác này.");

    public static IResult Answer(Refusal? refusal) =>
        refusal is null ? Results.NoContent() : Error(refusal.Status, refusal.Message);

    public static IResult AnswerNew((Guid? Id, Refusal? Refusal) result) =>
        result.Refusal is null ? Results.Ok(new { result.Id }) : Answer(result.Refusal);

    public static Actor GetActor(HttpContext http) => new(http.Features.Get<ICurrentUser>()?.Id, GetCallerAddress(http));

    public static IPAddress? GetCallerAddress(HttpContext http) =>
        http.Connection.RemoteIpAddress is { IsIPv4MappedToIPv6: true } mapped ? mapped.MapToIPv4() : http.Connection.RemoteIpAddress;
}
