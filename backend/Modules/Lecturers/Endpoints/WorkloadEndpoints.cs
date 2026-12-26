using Fms.Lecturers.Data;
using Fms.Lecturers.Models;
using Fms.Shared.Interfaces;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using static Fms.Shared.Http.ApiResponses;

namespace Fms.Lecturers.Endpoints;

internal static class WorkloadEndpoints
{
    internal static void MapWorkloads(this IEndpointRouteBuilder routes)
    {
        var api = routes.MapGroup("/api/v1").RequireAuthorization();

        api.MapGet("/workloads", async ([AsParameters] WorkloadQuery query, HttpContext http, WorkloadReader workloads, CancellationToken ct) =>
        {
            http.Response.Headers.CacheControl = "no-store";
            if (WorkloadScope.For(GetActive(http)) is not { } scope) return Forbidden();
            if (WorkloadFilter.Read(query) is not { } filter) return Error(400, "Bộ lọc hoặc số trang không hợp lệ.");
            if (filter.Overloaded && !scope.SeesNumbers) return Forbidden();
            return Results.Ok(await workloads.FindAsync(filter, scope, ct));
        });

        api.MapGet("/workloads/export", WorkloadExport.ReadAsync);

        api.MapGet("/my-workload", async (short academicYear, HttpContext http, WorkloadReader workloads, CancellationToken ct) =>
        {
            http.Response.Headers.CacheControl = "no-store";
            return WorkloadScope.HasOwnWorkload(GetActive(http))
                ? Results.Ok(await workloads.ReadOwnAsync(http.Features.Get<ICurrentUser>()!.Id, academicYear, ct))
                : Forbidden();
        });

        api.MapPost("/workloads/close", async (YearInput input, HttpContext http, WorkloadStore workloads, CancellationToken ct) =>
        {
            if (!IsAppRequest(http)) return MissingHeader();
            return GetActive(http) is { IsDeanInPerson: true, FacultyId: { } faculty }
                ? Answer(await workloads.CloseAsync(faculty, input.AcademicYear, GetActor(http), ct))
                : Forbidden();
        });
    }

    private static Assignment GetActive(HttpContext http) => http.Features.Get<ICurrentUser>()!.Active;
}
