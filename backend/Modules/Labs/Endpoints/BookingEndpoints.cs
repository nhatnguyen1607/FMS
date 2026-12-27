using Fms.Labs.Data;
using Fms.Labs.Models;
using Fms.Shared.Http;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using static Fms.Labs.Endpoints.LabEndpoints;
using static Fms.Shared.Http.ApiResponses;

namespace Fms.Labs.Endpoints;

internal static class BookingEndpoints
{
    private static readonly string[] Statuses = ["PENDING", "APPROVED", "REJECTED", "CANCELLED"];

    internal static void MapBookings(this RouteGroupBuilder api)
    {
        var bookings = api.MapGroup("/bookings");
        bookings.MapGet("", (HttpContext http, BookingReader reader, CancellationToken ct) =>
            ReadUseAsync(http, async scope => LabFilter.Read(http.Request.Query, Statuses, bookings: true) is { } filter
                ? Results.Ok(await reader.ListAsync(filter, scope, ct)) : BadFilter()));
        bookings.MapGet("/{id:guid}", (Guid id, HttpContext http, BookingReader reader, CancellationToken ct) =>
            ReadUseAsync(http, async scope => Detail(await reader.DetailAsync(id, scope, ct))));

        bookings.MapPost("", (BookingInput input, HttpContext http, BookingChanges store, CancellationToken ct) =>
            WriteAsync(http, LabRules.CanBook, async scope =>
            {
                var result = await store.SaveAsync(null, input, scope, GetActor(http), ct);
                return result.Refusal is { } refusal ? Answer(refusal) : Results.Ok(new { result.Id, result.Warnings });
            }));
        bookings.MapPut("/{id:guid}", (Guid id, BookingInput input, HttpContext http, BookingChanges store, CancellationToken ct) =>
            WriteAsync(http, LabRules.CanBook, async scope =>
            {
                var result = await store.SaveAsync(id, input, scope, GetActor(http), ct);
                return result.Refusal is { } refusal ? Answer(refusal) : Results.Ok(new { result.Warnings });
            }));
        bookings.MapPost("/{id:guid}/approve", (Guid id, VersionInput input, HttpContext http, BookingChanges store, CancellationToken ct) =>
            WriteAsync(http, LabRules.CanDecide, async scope =>
                Answer(await store.DecideAsync(id, new(input.Version), null, false, scope, GetActor(http), ct))));
        bookings.MapPost("/{id:guid}/reject", (Guid id, ReasonInput input, HttpContext http, BookingChanges store, CancellationToken ct) =>
            WriteAsync(http, LabRules.CanDecide, async scope =>
                Answer(await store.DecideAsync(id, new(input.Version), input, false, scope, GetActor(http), ct))));
        bookings.MapPost("/{id:guid}/cancel", (Guid id, VersionInput input, HttpContext http, BookingChanges store, CancellationToken ct) =>
            WriteAsync(http, LabRules.CanBook, async scope =>
                Answer(await store.DecideAsync(id, new(input.Version), null, true, scope, GetActor(http), ct))));
    }
}
