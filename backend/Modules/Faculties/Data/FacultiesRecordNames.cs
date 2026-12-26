using Fms.Shared.Infrastructure;
using Npgsql;

namespace Fms.Faculties.Data;

internal sealed class FacultiesRecordNames(NpgsqlDataSource source) : SqlRecordNames(source, new()
{
    ["faculties"] = "SELECT id, name, id FROM faculties WHERE id=ANY(@ids)",
    ["departments"] = "SELECT id, name, id FROM departments WHERE id=ANY(@ids)",
});
