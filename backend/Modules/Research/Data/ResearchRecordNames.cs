using Fms.Shared.Infrastructure;
using Npgsql;

namespace Fms.Research.Data;

internal sealed class ResearchRecordNames(NpgsqlDataSource source) : SqlRecordNames(source, new()
{
    ["research_outputs"] = "SELECT id, title, id FROM research_outputs",
    ["student_projects"] = "SELECT id, title, id FROM student_projects",
    ["conferences"] = "SELECT id, name, id FROM conferences",
});
