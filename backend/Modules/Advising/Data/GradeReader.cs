using System.Data;
using System.Text.Json.Serialization;
using Fms.Advising.Models;
using Fms.Shared.Infrastructure;
using Npgsql;

namespace Fms.Advising.Data;

internal sealed class GradeReader(NpgsqlDataSource database, AdvisingPage pages)
{
    private const string Source = "FROM course_results r JOIN courses c ON c.id=r.course_id JOIN departments d ON d.id=c.department_id";
    private const string SemesterScope = $"EXISTS (SELECT 1 {Source} WHERE r.semester_id=t.id AND {AdvisingScope.Grades})";
    private const string CourseSemesterScope = $"EXISTS (SELECT 1 {Source} WHERE r.semester_id=t.id AND c.id=@id AND {AdvisingScope.Grades})";
    private const string Failure = "count(*) FILTER (WHERE NOT r.passed) * 10 > count(*) * 3";
    private const string HighFailure = $"CASE WHEN {AdvisingScope.VisibleDistribution} THEN {Failure} END";
    private static readonly string Buckets = string.Join(", ", Enumerable.Range(0, 10)
        .Select(bucket => $"count(*) FILTER (WHERE least(9, floor(r.score))={bucket})"));
    private static readonly string Metrics = $"""
        count(*), CASE WHEN {AdvisingScope.VisibleDistribution} THEN round(avg(r.score), 2) END,
        CASE WHEN {AdvisingScope.VisibleDistribution} THEN count(*) FILTER (WHERE NOT r.passed) END,
        CASE WHEN {AdvisingScope.VisibleDistribution} THEN round(100.0 * count(*) FILTER (WHERE NOT r.passed) / count(*), 1) END,
        CASE WHEN {AdvisingScope.VisibleDistribution} THEN ARRAY[{Buckets}] END, {HighFailure}
        """;
    private const string Filtered = $"""
        {Source} WHERE r.semester_id=@semester AND {AdvisingScope.Grades}
            AND (@filter_department IS NULL OR d.id=@filter_department)
            AND (@search IS NULL OR c.code ILIKE @search OR c.name ILIKE @search)
        GROUP BY c.id, d.id
        """;

    internal Task<object?> ListAsync(AdvisingScope scope, GradeFilter filter, CancellationToken ct) =>
        pages.ReadAsync(scope, filter.Semester, SemesterScope, filter, $"""
            SELECT count(*) FILTER (WHERE NOT @high OR high), count(*), count(*) FILTER (WHERE high)
            FROM (SELECT {HighFailure} AS high {Filtered}) courses
            """, $"""
            SELECT c.id, c.code, c.name, d.id, d.name, {Metrics}
            {Filtered} HAVING NOT @high OR ({HighFailure})
            ORDER BY CASE WHEN @high THEN count(*) FILTER (WHERE NOT r.passed)::numeric / count(*) END DESC,
                c.code LIMIT @size OFFSET @offset
            """, cmd =>
        {
            Sql.AddId(cmd, "filter_department", filter.Department);
            cmd.Parameters.AddWithValue("high", filter.HighFailure);
        }, r => new { courses = r.GetInt64(1), highFailure = r.GetInt64(2) }, ReadCourse, ct);

    internal async Task<object> AlertsAsync(AdvisingScope scope, int limit, CancellationToken ct)
    {
        await using var command = database.CreateCommand($"""
            WITH distributions AS (
                SELECT c.id, c.code, c.name, d.name AS department, t.id AS semester, t.code AS term,
                    dense_rank() OVER (PARTITION BY d.id ORDER BY t.starts_on DESC, t.code DESC) AS recency,
                    {HighFailure} AS high, 100.0 * count(*) FILTER (WHERE NOT r.passed) / count(*) AS rate
                {Source} JOIN semesters t ON t.id=r.semester_id
                WHERE {AdvisingScope.Grades}
                GROUP BY c.id, d.id, t.id
            )
            SELECT id, code, name, department, semester, term, round(rate, 1), count(*) OVER (),
                (SELECT count(DISTINCT semester) FROM distributions WHERE recency=1 AND high)
            FROM distributions WHERE recency=1 AND high ORDER BY rate DESC, code, id LIMIT @size
            """);
        scope.Add(command);
        command.Parameters.AddWithValue("size", limit);
        long total = 0, semesters = 0;
        var items = await Sql.ReadAllAsync(command, r =>
        {
            total = r.GetInt64(7);
            semesters = r.GetInt64(8);
            return new
            {
                id = r.GetGuid(0),
                code = r.GetString(1),
                name = r.GetString(2),
                departmentName = r.GetString(3),
                semester = new Semester(r.GetGuid(4), r.GetString(5)),
                failureRate = r.GetDecimal(6)
            };
        }, ct);
        return new { total, semesters, items };
    }

    internal async Task<object?> DetailAsync(AdvisingScope scope, Guid id, Guid? requested, CancellationToken ct)
    {
        await using var connection = await database.OpenConnectionAsync(ct);
        await using var transaction = await connection.BeginTransactionAsync(IsolationLevel.RepeatableRead, ct);
        var semester = await AdvisingPage.FindSemesterAsync(connection, transaction, scope, requested, CourseSemesterScope, ct,
            command => command.Parameters.AddWithValue("id", id));
        if (semester is null) return null;
        await using var course = Query($"""
            SELECT c.id, c.code, c.name, d.id, d.name, {Metrics}
            {Source} WHERE r.semester_id=@semester AND c.id=@id AND {AdvisingScope.Grades}
            GROUP BY c.id, d.id
            """);
        var item = (await Sql.ReadAllAsync(course, ReadCourse, ct)).SingleOrDefault();
        if (item is null) return null;
        await using var sections = Query($"""
            SELECT r.class_code, {Metrics}
            {Source} WHERE r.semester_id=@semester AND c.id=@id AND {AdvisingScope.Grades}
            GROUP BY r.class_code ORDER BY r.class_code
            """);
        var rows = await Sql.ReadAllAsync(sections, r => ReadMetrics(r, 1) with { ClassCode = r.GetString(0) }, ct);
        // The course total minus the other sections would tell the grade of the one student.
        if (scope.Role == "DepartmentHead" && rows.Exists(section => section.Results == 1))
            rows = rows.ConvertAll(section => new MetricsRow(section.Results, null, null, null, null, null) { ClassCode = section.ClassCode });
        return item with { Semester = semester, Sections = rows };

        NpgsqlCommand Query(string sql)
        {
            var command = new NpgsqlCommand(sql, connection, transaction);
            scope.Add(command);
            command.Parameters.AddWithValue("semester", semester.Id);
            command.Parameters.AddWithValue("id", id);
            return command;
        }
    }

    internal async Task<List<NamedItem>> DepartmentsAsync(AdvisingScope scope, CancellationToken ct)
    {
        await using var connection = await database.OpenConnectionAsync(ct);
        var departments = await DepartmentOption.ReadAllAsync(connection, scope.Active.FacultyId, null, ct);
        return departments.ConvertAll(d => new NamedItem(d.Id, d.Name));
    }

    private sealed record Course(Guid Id, string Code, string Name);
    private sealed record MetricsRow(long Results, decimal? Average, long? Failed, decimal? FailedPercent, long[]? Buckets, bool? HighFailure)
    {
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public Course? Course { get; init; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public NamedItem? Department { get; init; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? ClassCode { get; init; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public Semester? Semester { get; init; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public List<MetricsRow>? Sections { get; init; }
    }

    private static MetricsRow ReadCourse(NpgsqlDataReader r) => ReadMetrics(r, 5) with
    {
        Course = new(r.GetGuid(0), r.GetString(1), r.GetString(2)),
        Department = new(r.GetGuid(3), r.GetString(4))
    };

    private static MetricsRow ReadMetrics(NpgsqlDataReader r, int start)
    {
        return new(r.GetInt64(start), Sql.ReadValue<decimal>(r, start + 1), Sql.ReadValue<long>(r, start + 2),
            Sql.ReadValue<decimal>(r, start + 3), r.IsDBNull(start + 4) ? null : r.GetFieldValue<long[]>(start + 4),
            Sql.ReadValue<bool>(r, start + 5));
    }
}
