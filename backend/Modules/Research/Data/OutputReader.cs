using Fms.Files.Interfaces;
using Fms.Lecturers.Interfaces;
using Fms.Research.Models;
using Fms.Shared.Infrastructure;
using Npgsql;
using NpgsqlTypes;

namespace Fms.Research.Data;

/// <summary>Reads outputs with the hours that follow from the approved numbers.</summary>
internal sealed class OutputReader(NpgsqlDataSource database, ITeachingStandards standards, IFileStore files)
{
    /// <summary>The same DOI or the same title in one academic year is one output (UC-03 E1).</summary>
    internal const string IsSameWork = "o.academic_year=@same_year AND (lower(o.title)=lower(@same_title) OR lower(o.doi_or_code)=lower(@same_doi))";

    private const string FirstRequest = """
        (SELECT min(r.created_at) FROM research_authors r WHERE o.declared_by=@me AND r.output_id=o.id AND r.confirmed_at IS NULL)
        """;

    private const string WaitingSince = $"""
        coalesce({FirstRequest}, CASE {ResearchSql.Status} WHEN '{OutputStatus.Pending}' THEN o.updated_at WHEN '{OutputStatus.Verified}' THEN o.verified_at END)
        """;

    /// <summary>The declarer handles author requests. Only other people may review the output.</summary>
    private static readonly string MayDecide = $"""
        ({FirstRequest} IS NOT NULL OR (f.id=@scope_faculty AND NOT {ResearchSql.IsAuthor("author.lecturer_id=@me")}
            AND ((@verify AND {ResearchSql.Status}='{OutputStatus.Pending}') OR (@approve AND {ResearchSql.Status}='{OutputStatus.Verified}'))))
        """;

    private static readonly string Matching = $"""
        FROM research_outputs o JOIN users declarer ON declarer.id=o.declared_by
        LEFT JOIN faculties f ON f.id={ResearchSql.OutputFaculty}
        WHERE {ResearchSql.InScope} AND (NOT @mine OR {ResearchSql.IsAuthor("author.lecturer_id=@me")})
        AND (@year IS NULL OR o.academic_year=@year) AND (@category IS NULL OR o.category=@category
            OR (@category='INDEXED' AND o.category IN ('ISI_Q12','ISI_Q34','SCOPUS')))
        AND (NOT @waiting OR {MayDecide})
        AND (@faculty IS NULL OR {ResearchSql.IsAuthor($"{HomeFaculty.Of("author.lecturer_id")}=@faculty")})
        AND (@department IS NULL OR {ResearchSql.IsAuthor(ResearchSql.BelongsTo("author.lecturer_id", "@department"))})
        AND (@search IS NULL OR o.title ILIKE @search OR o.doi_or_code ILIKE @search
            OR {ResearchSql.IsAuthor("EXISTS (SELECT 1 FROM users u WHERE u.id=author.lecturer_id AND u.full_name ILIKE @search)")})
        """;

    private static readonly string SummaryColumns = $"""
        o.id,{ResearchSql.Status},{ResearchSql.ContentColumns},declarer.id,declarer.full_name,f.id,f.name,
        ARRAY(SELECT u.full_name FROM research_authors author JOIN users u ON u.id=author.lecturer_id
            WHERE author.output_id=o.id AND author.confirmed_at IS NOT NULL ORDER BY author.confirmed_at,u.id),
        (SELECT author.author_role FROM research_authors author WHERE author.output_id=o.id AND author.confirmed_at IS NOT NULL
            AND author.lecturer_id=@me),o.created_at,{WaitingSince}
        """;

    private const int SummaryWidth = 16;

    internal async Task<OutputPage> FindAsync(OutputFilter filter, ResearchScope scope, CancellationToken ct)
    {
        await using var connection = await database.OpenConnectionAsync(ct);
        var listed = $"{Matching} AND (@status IS NULL OR {ResearchSql.Status}=@status)";
        await using var command = new NpgsqlCommand($"""
            SELECT {string.Join(',', OutputStatus.All.Select(status => $"count(*) FILTER (WHERE {ResearchSql.Status}='{status}')::int"))} {Matching};
            SELECT count(*)::int {listed};
            SELECT {SummaryColumns},coalesce({MayDecide},false) {listed}
            ORDER BY CASE WHEN @waiting THEN {WaitingSince} END,o.academic_year DESC,o.created_at DESC,o.id LIMIT @size OFFSET @skip
            """, connection);
        ResearchSql.AddScope(command, scope);
        Sql.AddSearch(command, filter.Search);
        command.Parameters.AddWithValue("waiting", filter.Waiting);
        command.Parameters.AddWithValue("verify", scope.CanVerify);
        command.Parameters.AddWithValue("approve", scope.CanApprove);
        command.Parameters.AddWithValue("mine", filter.OnlyOwn);
        command.Parameters.AddWithValue("year", NpgsqlDbType.Smallint, (object?)filter.AcademicYear ?? DBNull.Value);
        Sql.AddText(command, "category", filter.Category);
        Sql.AddText(command, "status", filter.Status);
        Sql.AddId(command, "faculty", filter.FacultyId);
        Sql.AddId(command, "department", filter.DepartmentId);
        command.Parameters.AddWithValue("size", filter.PageSize);
        command.Parameters.AddWithValue("skip", (filter.Page - 1L) * filter.PageSize);

        var outputs = new List<OutputSummary>();
        OutputCounts counts;
        int total;
        await using (var reader = await command.ExecuteReaderAsync(ct))
        {
            await reader.ReadAsync(ct);
            counts = new(reader.GetInt32(0), reader.GetInt32(1), reader.GetInt32(2), reader.GetInt32(3));
            await reader.NextResultAsync(ct);
            await reader.ReadAsync(ct);
            total = reader.GetInt32(0);
            await reader.NextResultAsync(ct);
            while (await reader.ReadAsync(ct)) outputs.Add(ReadSummary(reader) with { MayDecide = reader.GetBoolean(SummaryWidth) });
        }
        return new(filter.OnlyOwn ? await AddOwnHoursAsync(connection, outputs, scope, ct) : outputs, total, filter.Page, filter.PageSize, counts);
    }

    /// <summary>Returns null when there is no such output in the scope.</summary>
    internal async Task<OutputDetail?> FindOneAsync(Guid id, ResearchScope scope, CancellationToken ct)
    {
        await using var connection = await database.OpenConnectionAsync(ct);
        await using var command = new NpgsqlCommand($"""
            SELECT {SummaryColumns},o.updated_at,evidence.file_name,verifier.full_name,o.verified_at,approver.full_name,o.approved_at,o.review_note
            FROM research_outputs o JOIN users declarer ON declarer.id=o.declared_by JOIN files evidence ON evidence.id=o.evidence_file_id
            LEFT JOIN faculties f ON f.id={ResearchSql.OutputFaculty}
            LEFT JOIN users verifier ON verifier.id=o.verified_by LEFT JOIN users approver ON approver.id=o.approved_by
            WHERE o.id=@id AND {ResearchSql.InScope}
            """, connection);
        command.Parameters.AddWithValue("id", id);
        ResearchSql.AddScope(command, scope);
        const int more = SummaryWidth;
        var found = await Sql.ReadAllAsync(command, reader => new
        {
            Summary = ReadSummary(reader),
            Version = reader.GetFieldValue<DateTimeOffset>(more),
            FileName = reader.GetString(more + 1),
            Review = new Review(Sql.ReadText(reader, more + 2), Sql.ReadValue<DateTimeOffset>(reader, more + 3), Sql.ReadText(reader, more + 4),
                Sql.ReadValue<DateTimeOffset>(reader, more + 5), Sql.ReadText(reader, more + 6)),
        }, ct);
        if (found.SingleOrDefault() is not { } output) return null;

        var hours = await ReadHoursAsync(connection, output.Summary, ct);
        var authors = await ReadAuthorsAsync(connection, id, hours, ct);
        var facts = new OutputFacts(id, output.Summary.Status, output.Summary.DeclaredBy.Id, output.Summary.FacultyId,
            output.Summary.Content.TotalAuthors, [.. authors.Select(author => new LinkedAuthor(author.Id, author.Role))]);
        var actions = OutputActions.For(scope, facts);
        var requests = actions.DecideAuthors ? await ReadRequestsAsync(connection, id, ct) : [];
        return new(output.Summary, output.Version, output.FileName, output.Review, authors, new(hours.Total, hours.LeadShare, hours.Missing),
            actions, requests);
    }

    /// <summary>Returns null when the output is not in the scope or its file is gone.</summary>
    internal async Task<StoredFile?> OpenEvidenceAsync(Guid id, ResearchScope scope, CancellationToken ct)
    {
        await using var command = database.CreateCommand(
            $"SELECT o.evidence_file_id FROM research_outputs o WHERE o.id=@id AND {ResearchSql.InScope}");
        command.Parameters.AddWithValue("id", id);
        ResearchSql.AddScope(command, scope);
        return await command.ExecuteScalarAsync(ct) is Guid fileId ? await files.OpenAsync(fileId, ct) : null;
    }

    /// <summary>
    /// Outputs of the whole school that are probably the same work. Shows only what a co-author needs to recognise it.
    /// </summary>
    internal async Task<List<OutputMatch>> FindMatchesAsync(short academicYear, string? title, string? doi, Guid personId, CancellationToken ct)
    {
        await using var command = database.CreateCommand($"""
            SELECT o.id,{ResearchSql.Status},{ResearchSql.ContentColumns},declarer.full_name,{ResearchSql.IsAuthor("author.lecturer_id=@me")},
                {ResearchSql.IsAuthor($"author.author_role='{AuthorRole.Lead}'")},
                (SELECT count(*)::int FROM research_authors author WHERE author.output_id=o.id AND author.confirmed_at IS NOT NULL),
                EXISTS (SELECT 1 FROM research_authors r WHERE r.output_id=o.id AND r.lecturer_id=@me AND r.confirmed_at IS NULL)
            FROM research_outputs o JOIN users declarer ON declarer.id=o.declared_by WHERE {IsSameWork} ORDER BY o.created_at
            """);
        AddWork(command, academicYear, title, doi);
        command.Parameters.AddWithValue("me", personId);
        return await Sql.ReadAllAsync(command, reader => new OutputMatch(reader.GetGuid(0), reader.GetString(1), ResearchSql.ReadContent(reader, 2),
            reader.GetString(8), reader.GetBoolean(9), reader.GetBoolean(10), reader.GetInt32(11), reader.GetBoolean(12)), ct);
    }

    internal async Task<List<OwnRequest>> OwnRequestsAsync(Guid person, CancellationToken ct)
    {
        await using var command = database.CreateCommand("""
            SELECT o.id,o.title,u.full_name,r.author_role,r.created_at FROM research_authors r
            JOIN research_outputs o ON o.id=r.output_id JOIN users u ON u.id=o.declared_by
            WHERE r.lecturer_id=@me AND r.confirmed_at IS NULL ORDER BY r.created_at,o.id
            """);
        command.Parameters.AddWithValue("me", person);
        return await Sql.ReadAllAsync(command, row => new OwnRequest(row.GetGuid(0), row.GetString(1), row.GetString(2),
            row.GetString(3), row.GetFieldValue<DateTimeOffset>(4)), ct);
    }

    private static async Task<List<AuthorRequest>> ReadRequestsAsync(NpgsqlConnection connection, Guid id, CancellationToken ct)
    {
        await using var command = new NpgsqlCommand("""
            SELECT u.id,u.full_name,d.name,r.author_role,r.created_at FROM research_authors r JOIN users u ON u.id=r.lecturer_id
            LEFT JOIN departments d ON d.id=u.department_id WHERE r.output_id=@id AND r.confirmed_at IS NULL ORDER BY r.created_at,u.id
            """, connection);
        command.Parameters.AddWithValue("id", id);
        return await Sql.ReadAllAsync(command, row => new AuthorRequest(row.GetGuid(0), row.GetString(1), Sql.ReadText(row, 2),
            row.GetString(3), row.GetFieldValue<DateTimeOffset>(4)), ct);
    }

    internal async Task<List<DepartmentOption>> ReadDepartmentsAsync(ResearchScope scope, CancellationToken ct)
    {
        await using var connection = await database.OpenConnectionAsync(ct);
        return await DepartmentOption.ReadAllAsync(connection, scope.FacultyId, scope.DepartmentId, ct);
    }

    internal static void AddWork(NpgsqlCommand command, short academicYear, string? title, string? doi)
    {
        command.Parameters.AddWithValue("same_year", academicYear);
        Sql.AddText(command, "same_title", title);
        Sql.AddText(command, "same_doi", doi);
    }

    private async Task<ResearchHours> ReadHoursAsync(NpgsqlConnection connection, OutputSummary output, CancellationToken ct)
    {
        var coefficients = output.FacultyId is { } faculty
            ? await standards.ReadCoefficientsAsync(connection, faculty, output.Content.AcademicYear, ct) : [];
        return ResearchHours.Read(coefficients, output.Content.Category, output.Content.TotalAuthors);
    }

    private async Task<List<OutputSummary>> AddOwnHoursAsync(NpgsqlConnection connection, List<OutputSummary> outputs, ResearchScope scope,
        CancellationToken ct)
    {
        var withHours = new List<OutputSummary>();
        foreach (var output in outputs)
        {
            var hours = await ReadHoursAsync(connection, output, ct);
            await using var command = connection.CreateCommand();
            var authors = await ResearchSql.ReadAuthorsAsync(command, output.Id, ct);
            var own = authors.FindIndex(author => author.Id == scope.UserId);
            withHours.Add(output with { OwnHours = hours.Split([.. authors.Select(author => author.Role)])[own] });
        }
        return withHours;
    }

    private static async Task<List<Author>> ReadAuthorsAsync(NpgsqlConnection connection, Guid id, ResearchHours hours, CancellationToken ct)
    {
        await using var command = new NpgsqlCommand("""
            SELECT u.id,u.full_name,d.name,author.author_role FROM research_authors author JOIN users u ON u.id=author.lecturer_id
            LEFT JOIN departments d ON d.id=u.department_id WHERE author.output_id=@id AND author.confirmed_at IS NOT NULL ORDER BY author.confirmed_at,u.id
            """, connection);
        command.Parameters.AddWithValue("id", id);
        var authors = await Sql.ReadAllAsync(command,
            reader => new Author(reader.GetGuid(0), reader.GetString(1), Sql.ReadText(reader, 2), reader.GetString(3), null), ct);
        return [.. authors.Zip(hours.Split([.. authors.Select(author => author.Role)]), (author, part) => author with { Hours = part })];
    }

    private static OutputSummary ReadSummary(NpgsqlDataReader reader) => new(reader.GetGuid(0), reader.GetString(1),
        ResearchSql.ReadContent(reader, 2), new(reader.GetGuid(8), reader.GetString(9)), Sql.ReadValue<Guid>(reader, 10), Sql.ReadText(reader, 11),
        reader.GetFieldValue<string[]>(12), Sql.ReadText(reader, 13), reader.GetFieldValue<DateTimeOffset>(14), Sql.ReadValue<DateTimeOffset>(reader, 15));
}
