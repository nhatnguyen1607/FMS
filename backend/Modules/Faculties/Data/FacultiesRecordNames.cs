using Fms.Shared.Infrastructure;
using Npgsql;

namespace Fms.Faculties.Data;

internal sealed class FacultiesRecordNames(NpgsqlDataSource source) : SqlRecordNames(source, new()
{
    ["faculties"] = "SELECT id, name || coalesce(' (' || code || ')',''), id FROM faculties",
    ["departments"] = "SELECT id, name || coalesce(' (' || code || ')',''), id FROM departments",
});
