using Fms.Lecturers.Interfaces;
using Fms.Research.Models;
using Fms.Shared.Infrastructure;
using Npgsql;

namespace Fms.Research.Data;

/// <summary>Brings the approved outputs to the yearly hours of each linked author.</summary>
internal sealed class ResearchWorkload(ITeachingStandards standards) : IWorkloadSource
{
    private sealed record ApprovedOutput(Guid Id, string Title, string Category, int TotalAuthors, Guid? FacultyId, Guid[] AuthorIds, string[] Roles);

    public WorkloadPart Part => WorkloadPart.Research;

    public async Task<IReadOnlyList<WorkloadItem>> ReadAsync(NpgsqlConnection connection, IReadOnlyCollection<Guid> lecturerIds,
        short academicYear, CancellationToken ct)
    {
        var people = lecturerIds.ToHashSet();
        var coefficients = new Dictionary<Guid, IReadOnlyList<Coefficient>>();
        var items = new List<WorkloadItem>();
        foreach (var output in await ReadOutputsAsync(connection, lecturerIds, academicYear, ct))
        {
            if (output.FacultyId is { } faculty && !coefficients.ContainsKey(faculty))
                coefficients.Add(faculty, await standards.ReadCoefficientsAsync(connection, faculty, academicYear, ct));
            var hours = ResearchHours.Read(output.FacultyId is { } own ? coefficients[own] : [], output.Category, output.TotalAuthors);
            var parts = hours.Split(output.Roles);
            items.AddRange(output.AuthorIds.Select((author, index) => new WorkloadItem(author, output.Id, output.Title,
                Describe(output.Roles[index], output.TotalAuthors), parts[index], hours.Missing)).Where(item => people.Contains(item.LecturerId)));
        }
        return items;
    }

    public async Task<string?> DescribeOpenWorkAsync(NpgsqlConnection connection, Guid facultyId, IReadOnlyCollection<Guid> lecturerIds,
        short academicYear, CancellationToken ct)
    {
        await using var command = new NpgsqlCommand($"""
            SELECT count(*) FROM research_outputs o WHERE o.academic_year=@year
                AND {ResearchSql.Status} IN ('{OutputStatus.Pending}','{OutputStatus.Verified}')
                AND ({ResearchSql.OutputFaculty}=@faculty OR {ResearchSql.IsAuthor("author.lecturer_id=ANY(@lecturers)")})
            """, connection);
        command.Parameters.AddWithValue("year", academicYear);
        command.Parameters.AddWithValue("faculty", facultyId);
        command.Parameters.AddWithValue("lecturers", lecturerIds.ToArray());
        return await command.ExecuteScalarAsync(ct) is long and > 0 and var open ? $"{open} công trình nghiên cứu đang chờ xác nhận hoặc duyệt." : null;
    }

    private static async Task<List<ApprovedOutput>> ReadOutputsAsync(NpgsqlConnection connection, IReadOnlyCollection<Guid> lecturerIds,
        short academicYear, CancellationToken ct)
    {
        await using var command = new NpgsqlCommand($"""
            SELECT o.id,o.title,o.category,o.total_authors,{ResearchSql.OutputFaculty},
                ARRAY(SELECT author.lecturer_id FROM research_authors author WHERE author.output_id=o.id
                    AND author.confirmed_at IS NOT NULL ORDER BY author.confirmed_at,author.lecturer_id),
                ARRAY(SELECT author.author_role FROM research_authors author WHERE author.output_id=o.id
                    AND author.confirmed_at IS NOT NULL ORDER BY author.confirmed_at,author.lecturer_id)
            FROM research_outputs o WHERE o.academic_year=@year AND o.approved_at IS NOT NULL
                AND {ResearchSql.IsAuthor("author.lecturer_id=ANY(@lecturers)")} ORDER BY o.title,o.id
            """, connection);
        command.Parameters.AddWithValue("year", academicYear);
        command.Parameters.AddWithValue("lecturers", lecturerIds.ToArray());
        return await Sql.ReadAllAsync(command, reader => new ApprovedOutput(reader.GetGuid(0), reader.GetString(1), reader.GetString(2),
            reader.GetInt32(3), Sql.ReadValue<Guid>(reader, 4), reader.GetFieldValue<Guid[]>(5), reader.GetFieldValue<string[]>(6)), ct);
    }

    private static string Describe(string role, int totalAuthors) =>
        $"{(role == AuthorRole.Lead ? "Tác giả chính" : "Đồng tác giả")} · {totalAuthors} tác giả";
}
