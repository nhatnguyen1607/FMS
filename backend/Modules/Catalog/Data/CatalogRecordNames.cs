using Fms.Shared.Infrastructure;
using Npgsql;

namespace Fms.Catalog.Data;

internal sealed class CatalogRecordNames(NpgsqlDataSource source) : SqlRecordNames(source, new()
{
    ["semesters"] = "SELECT id, code, id FROM semesters WHERE id=ANY(@ids)",
    ["majors"] = "SELECT id, name, id FROM majors WHERE id=ANY(@ids)",
    ["courses"] = "SELECT id, name, id FROM courses WHERE id=ANY(@ids)",
    ["students"] = "SELECT id, full_name, id FROM students WHERE id=ANY(@ids)",
    ["programs"] = "SELECT id, name, id FROM programs WHERE id=ANY(@ids)",
    ["program_outcomes"] = "SELECT id, code, program_id FROM program_outcomes WHERE id=ANY(@ids)",
});
