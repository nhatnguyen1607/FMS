using Fms.Labs.Data;
using Fms.Labs.Models;
using Fms.Shared.Http;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using static Fms.Labs.Endpoints.LabEndpoints;
using static Fms.Shared.Http.ApiResponses;

namespace Fms.Labs.Endpoints;

internal static class RoomEndpoints
{
    internal static void MapRooms(this RouteGroupBuilder api)
    {
        var rooms = api.MapGroup("/rooms");
        rooms.MapGet("", (HttpContext http, RoomReader reader, CancellationToken ct) =>
            ReadAsync(http, async scope => LabFilter.Read(http.Request.Query, [], rooms: true) is { } filter
                ? Results.Ok(await reader.ListAsync(filter, scope, ct)) : BadFilter()));
        rooms.MapGet("/options", (HttpContext http, RoomReader reader, CancellationToken ct) =>
            ReadAsync(http, async scope => LabRules.CanBook(scope) ? Results.Ok(await reader.OptionsAsync(scope, ct)) : Forbidden()));
        rooms.MapGet("/{id:guid}", (Guid id, HttpContext http, RoomReader reader, CancellationToken ct) =>
            ReadAsync(http, async scope => Detail(await reader.DetailAsync(id, scope, ct))));
        rooms.MapGet("/{id:guid}/schedule", (Guid id, HttpContext http, RoomReader reader, CancellationToken ct) =>
            ReadAsync(http, async scope => QueryValues.TryReadDay(http.Request.Query["from"], out var day) && (day is null || day <= DateOnly.MaxValue.AddDays(-6))
                ? Detail(await reader.ScheduleAsync(id, day, scope, ct)) : BadFilter()));

        rooms.MapPost("", (RoomInput input, HttpContext http, RoomChanges store, CancellationToken ct) =>
            WriteAsync(http, LabRules.CanManage, async _ => AnswerNew(await store.CreateAsync(input, GetActor(http), ct))));
        rooms.MapPut("/{id:guid}", (Guid id, RoomInput input, HttpContext http, RoomChanges store, CancellationToken ct) =>
            WriteAsync(http, LabRules.CanManage, async scope => Answer(await store.EditAsync(id, input, scope, GetActor(http), ct))));
        rooms.MapDelete("/{id:guid}", (Guid id, string? version, HttpContext http, RoomChanges store, CancellationToken ct) =>
            WriteAsync(http, LabRules.CanManage, async scope => Answer(await store.DeleteAsync(id, VersionCheck.From(version), scope, GetActor(http), ct))));
        rooms.MapPost("/{id:guid}/equipment", (Guid id, EquipmentInput input, HttpContext http, EquipmentChanges store, CancellationToken ct) =>
            WriteAsync(http, LabRules.CanManage, async scope => AnswerNew(await store.CreateAsync(id, input, scope, GetActor(http), ct))));
        api.MapPut("/equipment/{id:guid}", (Guid id, EquipmentInput input, HttpContext http, EquipmentChanges store, CancellationToken ct) =>
            WriteAsync(http, LabRules.CanManage, async scope => Answer(await store.EditAsync(id, input, scope, GetActor(http), ct))));
        api.MapDelete("/equipment/{id:guid}", (Guid id, string? version, HttpContext http, EquipmentChanges store, CancellationToken ct) =>
            WriteAsync(http, LabRules.CanManage, async scope => Answer(await store.DeleteAsync(id, VersionCheck.From(version), scope, GetActor(http), ct))));
    }
}
