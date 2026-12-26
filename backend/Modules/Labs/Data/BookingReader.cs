using System.Data;
using Fms.Labs.Models;
using Fms.Shared.Infrastructure;
using Npgsql;

namespace Fms.Labs.Data;

internal sealed class BookingReader(NpgsqlDataSource database, LabPage lists, LabClashes clashes)
{
    private const string Joins = """
        FROM lab_bookings b JOIN lab_rooms r ON r.id=b.room_id JOIN users u ON u.id=b.booked_by
        LEFT JOIN departments d ON d.id=b.department_id
        """;
    private const string Filtered = $"""
        (@status IS NULL OR b.status=@status) AND (NOT @waiting OR {LabRules.DecidableBooking})
        """;
    private const string From = $"""
        {Joins}
        WHERE {LabScope.Bookings} AND (NOT @mine OR b.booked_by=@person)
            AND (@room IS NULL OR b.room_id=@room) AND (@facultyFilter IS NULL OR r.faculty_id=@facultyFilter)
            AND (@departmentFilter IS NULL OR b.department_id=@departmentFilter)
            AND (@from IS NULL OR b.used_on>=@from) AND (@to IS NULL OR b.used_on<=@to)
            AND (@search IS NULL OR b.purpose ILIKE @search OR r.code ILIKE @search OR r.name ILIKE @search OR u.full_name ILIKE @search)
        """;
    private const string Item = $"""
        b.id,r.id,r.code,r.name,b.used_on,b.first_period,b.last_period,u.id,u.full_name,d.id,d.name,b.purpose,b.people_count,
        b.status,b.created_at,{LabRules.DecidableBooking}
        """;

    internal Task<object> ListAsync(LabFilter filter, LabScope scope, CancellationToken ct) =>
        lists.ReadAsync(filter, scope, $"""
            SELECT count(*) FILTER (WHERE {Filtered}),count(*) FILTER (WHERE b.status='PENDING'),
                count(*) FILTER (WHERE b.status='APPROVED'),count(*) FILTER (WHERE b.status='REJECTED'),
                count(*) FILTER (WHERE b.status='CANCELLED'),count(*) FILTER (WHERE {LabRules.DecidableBooking}) {From}
            """, $"""
            SELECT {Item} {From} AND ({Filtered})
            ORDER BY CASE WHEN @waiting THEN b.created_at END,
                {LabRules.DecidableBooking} DESC,CASE WHEN {LabRules.DecidableBooking} THEN abs(b.used_on - {VietnamDate.Today}) END,
                b.used_on DESC,b.id LIMIT @size OFFSET @offset
            """, row => new
        {
            pending = row.GetInt64(1), approved = row.GetInt64(2), rejected = row.GetInt64(3),
            cancelled = row.GetInt64(4), waiting = row.GetInt64(5)
        }, ReadItem, ct);

    internal async Task<object?> DetailAsync(Guid id, LabScope scope, CancellationToken ct)
    {
        await using var connection = await database.OpenConnectionAsync(ct);
        await using var transaction = await connection.BeginTransactionAsync(IsolationLevel.RepeatableRead, ct);
        await using var command = new NpgsqlCommand($"""
            SELECT {Item},f.id,f.name,r.capacity,reviewer.full_name,b.reviewed_at,b.review_note,b.updated_at,{VietnamDate.Today}
            {Joins} JOIN faculties f ON f.id=r.faculty_id LEFT JOIN users reviewer ON reviewer.id=b.reviewed_by
            WHERE b.id=@id AND {LabScope.Bookings}
            """, connection, transaction);
        scope.Add(command);
        command.Parameters.AddWithValue("id", id);
        command.Parameters.AddWithValue("mayDecide", LabRules.CanDecide(scope));
        var (detail, today) = (await Sql.ReadAllAsync(command, row => (ReadDetail(row), row.GetFieldValue<DateOnly>(23)), ct)).SingleOrDefault();
        if (detail is null) return null;
        var item = detail.Item;
        IReadOnlyList<string> warnings = [];
        if (LabRules.MayEdit(item.Status))
        {
            var conflicts = await clashes.CheckAsync(connection, transaction, id, item.BookedBy.Id, item.Room.Code,
                item.UsedOn, item.FirstPeriod, item.LastPeriod, ct);
            List<string> found = [.. conflicts.Certain, .. conflicts.Waiting];
            if (item.PeopleCount > detail.Capacity) found.Insert(0, LabRules.TooSmall(detail.Capacity).Message);
            if (item.UsedOn < today) found.Insert(0, LabRules.Past.Message);
            warnings = found;
        }
        var canChange = LabRules.CanChangeBooking(scope, item.BookedBy.Id);
        var actions = new
        {
            canEdit = canChange && LabRules.MayEdit(item.Status),
            canCancel = canChange && LabRules.MayCancel(item.Status, item.UsedOn, today), canDecide = item.MayDecide
        };
        return new
        {
            item.Id, item.Room, item.UsedOn, item.FirstPeriod, item.LastPeriod, item.BookedBy, item.Department,
            item.Purpose, item.PeopleCount, item.Status, item.CreatedAt, item.MayDecide, detail.Faculty, detail.Capacity,
            detail.ReviewedBy, detail.ReviewedAt, detail.ReviewNote, warnings, detail.Version, actions
        };
    }

    private static BookingItem ReadItem(NpgsqlDataReader row) => new(row.GetGuid(0), new(row.GetGuid(1), row.GetString(2), row.GetString(3)),
        row.GetFieldValue<DateOnly>(4), row.GetInt16(5), row.GetInt16(6), new(row.GetGuid(7), row.GetString(8)),
        row.IsDBNull(9) ? null : new(row.GetGuid(9), row.GetString(10)), row.GetString(11), row.GetInt32(12), row.GetString(13),
        row.GetFieldValue<DateTimeOffset>(14), row.GetBoolean(15));

    private static BookingDetail ReadDetail(NpgsqlDataReader row) => new(ReadItem(row), new(row.GetGuid(16), row.GetString(17)),
        row.GetInt32(18), Sql.ReadText(row, 19), Sql.ReadValue<DateTimeOffset>(row, 20), Sql.ReadText(row, 21),
        row.GetFieldValue<DateTimeOffset>(22));
}
