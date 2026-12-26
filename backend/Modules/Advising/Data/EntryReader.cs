using System.Data;
using Fms.Advising.Models;
using Fms.Files.Interfaces;
using Fms.Shared.Http;
using Fms.Shared.Infrastructure;
using Npgsql;

namespace Fms.Advising.Data;

internal sealed class EntryReader(NpgsqlDataSource database, IFileStore files)
{
    private const string Source = $"""
        FROM advising_entries e JOIN student_classes c ON c.id=e.class_id
        {AdvisingScope.CurrentAdviser}
        LEFT JOIN students s ON s.id=e.student_id
        JOIN users writer ON writer.id=e.written_by
        LEFT JOIN files f ON f.id=e.file_id
        WHERE {AdvisingScope.Classes}
        """;
    private const string Filtered = $"""
        {Source}
        AND (@class IS NULL OR c.id=@class) AND (@student IS NULL OR s.id=@student)
        AND (@filter_faculty IS NULL OR c.faculty_id=@filter_faculty)
        AND (@from IS NULL OR e.held_on>=@from) AND (@to IS NULL OR e.held_on<=@to)
        AND (@search IS NULL OR c.code ILIKE @search OR s.student_code ILIKE @search OR s.full_name ILIKE @search
            OR writer.full_name ILIKE @search OR writer.staff_code ILIKE @search OR e.content ILIKE @search)
        """;
    private const string Fields = """
        e.id, c.id, c.code, e.kind, e.held_on, s.id, s.student_code, s.full_name, e.content, e.follow_up,
        e.file_id, writer.id, writer.full_name, e.created_at, e.updated_at, a.lecturer_id, f.file_name, f.size_bytes, s.class_id
        """;
    private const string Page = $"""
        SELECT {Fields} {Filtered} AND (@kind IS NULL OR e.kind=@kind)
        ORDER BY e.held_on DESC, e.created_at DESC, e.id DESC LIMIT @size OFFSET @offset
        """;

    internal async Task<object> ListAsync(AdvisingScope scope, EntryFilter filter, CancellationToken ct)
    {
        await using var connection = await database.OpenConnectionAsync(ct);
        await using var transaction = await connection.BeginTransactionAsync(IsolationLevel.RepeatableRead, ct);
        var (total, counts, items) = await Sql.ReadPageAsync(connection, transaction, $"""
            SELECT count(*) FILTER (WHERE @kind IS NULL OR e.kind=@kind),
                count(*) FILTER (WHERE e.kind='CLASS_MEETING'), count(*) FILTER (WHERE e.kind='COUNSELLING')
            {Filtered}
            """, Page, command => filter.Add(command, scope),
            r => new { meetings = r.GetInt64(1), counselling = r.GetInt64(2) }, r => Item(r).Item, ct);
        return new { items, total, filter.Page, filter.PageSize, counts };
    }

    internal async Task<object?> DetailAsync(AdvisingScope scope, Guid id, CancellationToken ct)
    {
        await using var connection = await database.OpenConnectionAsync(ct);
        await using var transaction = await connection.BeginTransactionAsync(IsolationLevel.RepeatableRead, ct);
        await using var command = new NpgsqlCommand($"SELECT {Fields} {Source} AND e.id=@id", connection, transaction);
        scope.Add(command);
        command.Parameters.AddWithValue("id", id);
        var record = (await Sql.ReadAllAsync(command, Item, ct)).SingleOrDefault();
        if (record is null) return null;
        var item = record.Item;
        await using var history = new NpgsqlCommand("""
            SELECT l.created_at, (l.old_value->>'heldOn')::date, s.id, s.student_code, s.full_name,
                l.old_value->>'content', l.old_value->>'followUp', f.file_name,
                l.old_value ? 'studentId', l.old_value ? 'followUp', l.old_value ? 'fileId'
            FROM audit_logs l LEFT JOIN students s ON s.id=(l.old_value->>'studentId')::uuid
            LEFT JOIN files f ON f.id=(l.old_value->>'fileId')::uuid
            WHERE l.record_type='advising_entries' AND l.record_id=@id AND l.action='advising_entry.edited'
            ORDER BY l.created_at DESC, l.id DESC
            """, connection, transaction);
        history.Parameters.AddWithValue("id", id);
        // Apply the old values backwards. An absent field stayed the same, a JSON null clears it.
        var previous = new EntryVersion(record.Version, item.HeldOn, item.Student, item.Content, item.FollowUp, record.File?.Name);
        var versions = await Sql.ReadAllAsync(history, r =>
        {
            previous = new(r.GetDateTime(0), Sql.ReadValue<DateOnly>(r, 1) ?? previous.HeldOn,
                r.GetBoolean(8) ? ReadStudent(r, 2) : previous.Student, Sql.ReadText(r, 5) ?? previous.Content,
                r.GetBoolean(9) ? Sql.ReadText(r, 6) : previous.FollowUp, r.GetBoolean(10) ? Sql.ReadText(r, 7) : previous.FileName);
            return previous;
        }, ct);
        return new
        {
            item.Id, item.Class, item.Kind, item.HeldOn, item.Student, item.Content, item.FollowUp, item.HasFile,
            item.WrittenBy, item.CreatedAt, item.UpdatedAt, record.Version, record.File,
            actions = new
            {
                canEdit = AdvisingRules.CanEdit(scope, record.Adviser, item.WrittenBy.Id),
                canSeeResults = AdvisingRules.WholeFaculty(scope) || (AdvisingRules.Results(scope) && record.StudentClass == item.Class.Id)
            },
            versions
        };
    }

    internal async Task<StoredFile?> OpenAsync(AdvisingScope scope, Guid id, CancellationToken ct)
    {
        await using var command = database.CreateCommand($"SELECT e.file_id {Source} AND e.id=@id");
        scope.Add(command);
        command.Parameters.AddWithValue("id", id);
        if (await command.ExecuteScalarAsync(ct) is not Guid fileId) return null;
        return await files.OpenAsync(fileId, ct) is { } file ? file with { Id = null } : null;
    }

    internal async Task<List<object?[]>> ExportAsync(AdvisingScope scope, EntryFilter filter, CancellationToken ct)
    {
        await using var command = database.CreateCommand(Page);
        (filter with { Page = 1, PageSize = ExcelExport.MaxRows + 1 }).Add(command, scope);
        return await Sql.ReadAllAsync<object?[]>(command, r =>
        {
            var row = Item(r).Item;
            return [row.Class.Code, row.Kind == EntryInput.Meeting ? "Họp lớp" : "Tư vấn học tập", row.HeldOn,
                row.Student?.Code, row.Student?.Name, row.Content, row.FollowUp, row.WrittenBy.Name, row.HasFile ? "Có" : "Không"];
        }, ct);
    }

    private sealed record Entry(Guid Id, ClassName Class, string Kind, DateOnly HeldOn, StudentName? Student, string Content,
        string? FollowUp, bool HasFile, NamedItem WrittenBy, DateTime CreatedAt, DateTime? UpdatedAt);
    private sealed record EntryVersion(DateTime ReplacedAt, DateOnly HeldOn, StudentName? Student, string Content,
        string? FollowUp, string? FileName);
    private sealed record Attachment(string Name, long Size);
    private sealed record Record(Entry Item, DateTime Version, Guid? Adviser, Attachment? File, Guid? StudentClass);

    private static Record Item(NpgsqlDataReader r)
    {
        var created = r.GetDateTime(13);
        var updated = r.GetDateTime(14);
        var item = new Entry(r.GetGuid(0), new(r.GetGuid(1), r.GetString(2)), r.GetString(3), r.GetFieldValue<DateOnly>(4),
            ReadStudent(r, 5), r.GetString(8), Sql.ReadText(r, 9), !r.IsDBNull(10), new(r.GetGuid(11), r.GetString(12)),
            created, updated == created ? null : updated);
        return new(item, updated, Sql.ReadValue<Guid>(r, 15), r.IsDBNull(16) ? null : new(r.GetString(16), r.GetInt64(17)), Sql.ReadValue<Guid>(r, 18));
    }

    private static StudentName? ReadStudent(NpgsqlDataReader r, int start) =>
        r.IsDBNull(start) ? null : new(r.GetGuid(start), r.GetString(start + 1), r.GetString(start + 2));
}
