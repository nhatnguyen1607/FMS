using Fms.Shared.Infrastructure;
using Npgsql;

namespace Fms.Files.Data;

/// <summary>A file is known by the name it was uploaded with, its type and its size, never by its storage key.</summary>
internal sealed class FilesRecordNames(NpgsqlDataSource database) : SqlRecordNames(database, new()
{
    ["files"] = """
        SELECT id, file_name || ' (' || CASE content_type WHEN 'application/pdf' THEN 'PDF, ' ELSE '' END ||
            CASE WHEN size_bytes >= 1048576 THEN replace(round(size_bytes / 1048576.0, 1)::text, '.', ',') || ' MB'
                ELSE ceil(size_bytes / 1024.0)::int || ' KB' END || ')', id
        FROM files
        """,
});
