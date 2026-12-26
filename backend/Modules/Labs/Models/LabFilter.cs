using Fms.Shared.Http;
using Fms.Shared.Infrastructure;
using Microsoft.AspNetCore.Http;
using Npgsql;
using NpgsqlTypes;

namespace Fms.Labs.Models;

internal sealed record LabFilter(Guid? Id, string? Search, Guid? Faculty, Guid? Room, Guid? Department, bool? InUse, bool Broken, string? Status,
    DateOnly? From, DateOnly? To, bool Mine, bool Waiting, int Page, int PageSize)
{
    internal static LabFilter? Read(IQueryCollection query, string[] statuses, bool bookings = false, bool rooms = false)
    {
        var status = QueryValues.NullIfEmpty(query["status"]);
        var inUse = QueryValues.NullIfEmpty(query["inUse"]);
        if (!QueryValues.TryReadId(query["id"], out var id)
            || !QueryValues.TryReadSearch(query["search"], out var search)
            || !QueryValues.TryReadId(query["facultyId"], out var faculty)
            || !QueryValues.TryReadId(query["roomId"], out var room)
            || !QueryValues.TryReadId(query["departmentId"], out var department)
            || !QueryValues.TryReadDay(query["from"], out var from)
            || !QueryValues.TryReadDay(query["to"], out var to)
            || !QueryValues.TryReadFlag(query["mine"], out var mine)
            || !QueryValues.TryReadFlag(query["waiting"], out var waiting)
            || !QueryValues.TryReadFlag(query["broken"], out var broken)
            || !QueryValues.TryReadPage(query["page"], out var page)
            || !QueryValues.TryReadPageSize(query["pageSize"], out var size)
            || from > to || status is not null && !statuses.Contains(status)
            || rooms && inUse is not (null or "true" or "false"))
            return null;
        return new(id, search, faculty, room, bookings ? department : null, rooms && inUse is not null ? inUse == "true" : null,
            rooms && broken, status, from, to, bookings && mine, bookings && waiting, page, size);
    }

    internal void Add(NpgsqlCommand command, LabScope scope)
    {
        scope.Add(command);
        Sql.AddId(command, "only", Id);
        Sql.AddSearch(command, Search);
        Sql.AddId(command, "facultyFilter", Faculty);
        Sql.AddId(command, "room", Room);
        Sql.AddId(command, "departmentFilter", Department);
        Sql.AddText(command, "status", Status);
        command.Parameters.AddWithValue("inUse", NpgsqlDbType.Boolean, (object?)InUse ?? DBNull.Value);
        command.Parameters.AddWithValue("broken", Broken);
        command.Parameters.AddWithValue("from", NpgsqlDbType.Date, (object?)From ?? DBNull.Value);
        command.Parameters.AddWithValue("to", NpgsqlDbType.Date, (object?)To ?? DBNull.Value);
        command.Parameters.AddWithValue("mine", Mine);
        command.Parameters.AddWithValue("waiting", Waiting);
        command.Parameters.AddWithValue("mayDecide", LabRules.CanDecide(scope));
        command.Parameters.AddWithValue("size", PageSize);
        command.Parameters.AddWithValue("offset", (long)(Page - 1) * PageSize);
    }
}
