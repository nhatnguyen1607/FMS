using Microsoft.AspNetCore.Http;

namespace Fms.Shared.Http;

public static class ApiResponses
{
    public static bool IsAppRequest(HttpContext http) => http.Request.Headers["X-FMS-Request"] == "1";
    public static IResult Error(int status, string message) => Results.Problem(message, statusCode: status);
}
