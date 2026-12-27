using Fms.Shared.Infrastructure;
using Npgsql;

namespace Fms.Files.Data;

/// <summary>History can display and search only the PDF type and size.</summary>
internal sealed class FilesRecordNames(NpgsqlDataSource database) : SqlRecordNames(database, new()
{
    ["files"] = """
        SELECT id, 'PDF, ' ||
            CASE WHEN size_bytes >= 1048576 THEN replace(round(size_bytes / 1048576.0, 1)::text, '.', ',') || ' MB'
                ELSE ceil(size_bytes / 1024.0)::int || ' KB' END, id
        FROM files
        """,
});
