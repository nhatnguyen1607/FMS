using System.Text.Json;
using Fms.Accounts.Models;
using Fms.Shared.Infrastructure;
using Fms.Shared.Interfaces;
using Npgsql;
using NpgsqlTypes;

namespace Fms.Accounts.Data;

internal sealed class AuditReader(NpgsqlDataSource source, AuditNames names, RecordNameLookup lookup, IEnumerable<ILateHistory> late)
{
    /// <summary>Entries that no person signed for, but that are no data of the offices either.</summary>
    private const string OwnActions = "('user.sign_in_refused','delegation.expired')";

    private const string Matching = $"""
        FROM audit_logs l LEFT JOIN users u ON u.id=l.user_id
        WHERE (@search IS NULL OR u.full_name ILIKE @search OR u.email ILIKE @search OR u.staff_code ILIKE @search
            OR (l.record_type,l.record_id) IN (SELECT * FROM unnest(@found_types,@found_ids))
            OR (l.record_type='files' AND l.new_value->>'recordType'=ANY(@shown_types)
                AND (l.new_value->>'recordType',l.new_value->>'recordId') IN (SELECT * FROM unnest(@found_types,@found_ids::text[])))
            OR (l.record_type='sign_ins' AND l.new_value->>'email' ILIKE @search))
          AND (l.record_type=@type OR @type='{AuditFilter.EveryType}' OR (@type IS NULL AND l.record_type NOT IN ('sign_ins','files')))
          AND (@source IS NULL OR (@source='person')=(l.user_id IS NOT NULL OR l.action IN {OwnActions}))
          AND (@from IS NULL OR l.created_at >= (@from::timestamp AT TIME ZONE {VietnamDate.Zone}))
          AND (@to IS NULL OR l.created_at < ((@to + 1)::timestamp AT TIME ZONE {VietnamDate.Zone}))
        """;

    /// <summary>A class that is gone has no name any more, so its code stays readable.</summary>
    private static string Shown(string value) => $"""
        CASE WHEN l.record_type=ANY(@shown_types) THEN {value}
            WHEN {value} ? 'classCode' THEN jsonb_build_object('classCode',{value}->'classCode') END
        """;

    internal async Task<AuditPage> FindAsync(AuditFilter filter, CancellationToken ct)
    {
        foreach (var module in late) await module.RecordAsync(ct);
        // Downloads can also match the records an Admin manages.
        var searched = filter.RecordType is AuditFilter.EveryType or "files" ? null : filter.RecordType;
        var found = filter.Search is { } search ? await lookup.SearchAsync(searched, search, ct) : [];
        await using var command = source.CreateCommand($"""
            SELECT count(*) {Matching};
            SELECT l.id,l.created_at,u.id,u.full_name,u.email,l.action,l.record_type,l.record_id,host(l.ip_address),
                {Shown("l.old_value")},{Shown("l.new_value")}
            {Matching}
            ORDER BY l.created_at DESC,l.id DESC LIMIT @size OFFSET @offset
            """);
        Sql.AddSearch(command, filter.Search);
        command.Parameters.AddWithValue("shown_types", AuditItem.ShownValueTypes);
        command.Parameters.AddWithValue("found_types", found.Select(record => record.Type).ToArray());
        command.Parameters.AddWithValue("found_ids", found.Select(record => record.Id).ToArray());
        Sql.AddText(command, "type", filter.RecordType);
        Sql.AddText(command, "source", filter.Source);
        command.Parameters.AddWithValue("from", NpgsqlDbType.Date, (object?)filter.From ?? DBNull.Value);
        command.Parameters.AddWithValue("to", NpgsqlDbType.Date, (object?)filter.To ?? DBNull.Value);
        command.Parameters.AddWithValue("size", filter.PageSize);
        command.Parameters.AddWithValue("offset", ((long)filter.Page - 1) * filter.PageSize);

        var rows = new List<AuditItem>();
        long total;
        await using (var reader = await command.ExecuteReaderAsync(ct))
        {
            await reader.ReadAsync(ct);
            total = reader.GetInt64(0);
            await reader.NextResultAsync(ct);
            while (await reader.ReadAsync(ct)) rows.Add(ReadItem(reader));
        }

        return new(await names.ResolveAsync(rows, ct), total, filter.Page, filter.PageSize);
    }

    private static AuditItem ReadItem(NpgsqlDataReader reader) => new(reader.GetGuid(0), reader.GetDateTime(1),
        reader.IsDBNull(2) ? null : new(reader.GetGuid(2), reader.GetString(3), Sql.ReadText(reader, 4)),
        reader.GetString(5), reader.GetString(6), reader.GetGuid(7), Sql.ReadText(reader, 8),
        Sql.ReadValue<JsonElement>(reader, 9), Sql.ReadValue<JsonElement>(reader, 10));
}
