using Fms.Lecturers.Data;
using Fms.Lecturers.Models;
using Fms.Shared.Interfaces;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using static Fms.Shared.Http.ApiResponses;

namespace Fms.Lecturers.Endpoints;

internal static class RuleEndpoints
{
    internal static void MapFacultyRules(this IEndpointRouteBuilder routes)
    {
        var api = routes.MapGroup("/api/v1/faculty-rules").RequireAuthorization();

        api.MapGet("", async (short academicYear, Guid? facultyId, HttpContext http, RuleStore rules, CancellationToken ct) =>
        {
            http.Response.Headers.CacheControl = "no-store";
            if (GetScope(http) is not { } scope) return Forbidden();
            if (scope.FacultyId is not null && facultyId is not null && facultyId != scope.FacultyId) return Forbidden();
            return (scope.FacultyId ?? facultyId) is { } faculty
                ? Results.Ok(await rules.ReadAsync(faculty, academicYear, scope, ct))
                : Error(400, "Hãy chọn một Khoa.");
        });

        api.MapPut("", async (RuleSheetInput input, HttpContext http, RuleStore rules, CancellationToken ct) =>
        {
            if (!IsAppRequest(http)) return MissingHeader();
            if (GetScope(http) is not { CanEdit: true, FacultyId: { } faculty }) return Forbidden();
            return input.Read(out var values) is { } problem
                ? Error(400, problem)
                : Answer(await rules.SaveAsync(faculty, input.AcademicYear, values, new(input.Version), GetActor(http), ct));
        });

        api.MapPost("/approve", async (YearInput input, HttpContext http, RuleStore rules, CancellationToken ct) =>
        {
            if (!IsAppRequest(http)) return MissingHeader();
            return GetScope(http) is { CanApprove: true, FacultyId: { } faculty }
                ? Answer(await rules.ApproveAsync(faculty, input.AcademicYear, new(input.Version), GetActor(http), ct))
                : Forbidden();
        });
    }

    private static RuleScope? GetScope(HttpContext http) => RuleScope.For(http.Features.Get<ICurrentUser>()!.Active);
}
