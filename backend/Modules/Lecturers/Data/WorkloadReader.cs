using Fms.Lecturers.Interfaces;
using Fms.Lecturers.Models;
using Fms.Shared.Infrastructure;
using Npgsql;

namespace Fms.Lecturers.Data;

/// <summary>Adds up the yearly hours from the modules that know the work. A closed year is read as it was saved.</summary>
internal sealed class WorkloadReader(NpgsqlDataSource database, IEnumerable<IWorkloadSource> sources)
{
    private const string Columns = """
        SELECT u.id,u.full_name,u.staff_code,d.id,d.name,w.teaching_quota,w.research_quota,w.reduction_hours,
            w.teaching_hours,w.thesis_hours,w.research_hours,w.approved_at,closer.full_name
        FROM users u LEFT JOIN lecturer_workloads w ON w.user_id=u.id AND w.academic_year=@year
        LEFT JOIN users closer ON closer.id=w.approved_by
        LEFT JOIN departments d ON d.id=coalesce(u.department_id,(SELECT held.department_id FROM assignments held
            WHERE held.user_id=u.id AND held.department_id IS NOT NULL ORDER BY held.created_at,held.id LIMIT 1))
        """;

    /// <summary>A person counts with a quota of the year too, because roles may end during the year.</summary>
    private static readonly string WorksInFaculty = $"""
        {HomeFaculty.Of("u.id")}=@faculty AND w.approved_at IS NULL AND (w.id IS NOT NULL OR (u.status='ACTIVE' AND EXISTS (
            SELECT 1 FROM assignments role WHERE role.user_id=u.id AND role.role IN {HomeFaculty.AcademicRoles})))
        """;

    internal async Task<WorkloadPage> FindAsync(WorkloadFilter filter, WorkloadScope scope, CancellationToken ct)
    {
        await using var connection = await database.OpenConnectionAsync(ct);
        var all = await ReadFacultyAsync(connection, scope.FacultyId, filter.AcademicYear, ct);
        var people = all.Where(workload => scope.DepartmentId is null || workload.Person.DepartmentId == scope.DepartmentId)
            .Where(workload => filter.Matches(workload.Person)).ToList();
        var rows = people.Select(workload => WorkloadRow.For(workload, scope)).ToList();
        var candidates = filter.Overloaded
            ? people.Where(person => person.Overloaded).OrderByDescending(person => person.Share).Select(person => WorkloadRow.For(person, scope))
            : rows;
        var listed = candidates.Where(row => filter.State is null || row.State == filter.State).ToList();
        var counts = new WorkloadCounts(rows.Count(row => row.State == WorkloadState.Incomplete),
            rows.Count(row => row.State == WorkloadState.Below), rows.Count(row => row.State == WorkloadState.Met),
            scope.SeesNumbers ? people.Count(person => person.Overloaded) : null, rows.Sum(row => row.MissingHours ?? 0));
        var skipped = (int)Math.Min((filter.Page - 1L) * filter.PageSize, int.MaxValue);
        var (year, configured) = scope.SeesNumbers ? await ReadYearAsync(connection, scope.FacultyId, filter.AcademicYear, all, ct) : (null, false);
        var departments = scope.SeesNumbers ? all.GroupBy(person => (person.Person.DepartmentId, person.Person.Department))
            .Select(group => DepartmentHours.For(group, configured, group.Key.DepartmentId, group.Key.Department))
            .OrderBy(group => group.Id is null).ThenBy(group => group.Name).ThenBy(group => group.Id).ToArray() : null;
        return new([.. listed.Skip(skipped).Take(filter.PageSize)], listed.Count, filter.Page, filter.PageSize, counts,
            year, departments, scope.SeesNumbers ? DepartmentHours.For(all, configured) : null);
    }

    internal async Task<OwnWorkload> ReadOwnAsync(Guid personId, short academicYear, CancellationToken ct)
    {
        await using var connection = await database.OpenConnectionAsync(ct);
        await using var command = new NpgsqlCommand($"{Columns} WHERE u.id=@person", connection);
        command.Parameters.AddWithValue("person", personId);
        var (workloads, items) = await CalculateAsync(connection, command, academicYear, ct);
        var workload = workloads.Single();
        return new(academicYear, workload.State, workload.MissingHours,
            [.. workload.MissingForTeaching.Union(workload.MissingForResearch)], WorkloadNumbers.From(workload), workload.Closing?.At,
            [.. items.Select(entry => new OwnItem(entry.Part.ToString().ToUpperInvariant(), entry.Item.RecordId, entry.Item.Title,
                entry.Item.Detail, entry.Item.Hours, entry.Item.Missing))]);
    }

    /// <summary>After the year is closed, the lecturers it was closed for.</summary>
    internal async Task<List<Workload>> ReadFacultyAsync(NpgsqlConnection connection, Guid facultyId, short academicYear, CancellationToken ct)
    {
        var isClosed = await ClosedYears.FindAsync(connection, academicYear, facultyId, [], ct);
        await using var command = new NpgsqlCommand(
            $"{Columns} WHERE {(isClosed ? "w.faculty_id=@faculty" : WorksInFaculty)} ORDER BY u.full_name,u.id", connection);
        command.Parameters.AddWithValue("faculty", facultyId);
        return (await CalculateAsync(connection, command, academicYear, ct)).Workloads;
    }

    /// <summary>Why the year cannot be closed. Closing cannot be undone, so nothing may be missing or still open.</summary>
    internal async Task<(List<string> Problems, bool Configured)> FindProblemsAsync(NpgsqlConnection connection, Guid facultyId, short academicYear,
        IReadOnlyCollection<Workload> workloads, CancellationToken ct)
    {
        var problems = new List<string>();
        foreach (var number in await FindMissingSemestersAsync(connection, academicYear, ct))
            problems.Add($"Chưa nhận được học kỳ {number} năm học {academicYear}–{academicYear + 1} từ Phòng Đào tạo.");
        if (await FindRunningYearEndAsync(connection, academicYear, ct) is { } end)
            problems.Add($"Năm học kết thúc ngày {end:dd/MM/yyyy}.");
        if (workloads.Count == 0) problems.Add("Khoa chưa có giảng viên nào trong năm học này.");
        var configured = await HasApprovedRuleAsync(connection, facultyId, academicYear, ct);
        if (!configured) problems.Add("Khoa chưa có hệ số nào được duyệt cho năm học này.");
        var incomplete = workloads.Count(workload => !workload.IsComplete);
        if (incomplete > 0) problems.Add($"{incomplete} giảng viên còn thiếu số liệu.");
        foreach (var source in sources)
            if (await source.DescribeOpenWorkAsync(connection, facultyId, IdsOf(workloads), academicYear, ct) is { } open)
                problems.Add(open);
        return (problems, configured);
    }

    private async Task<(YearState? Year, bool Configured)> ReadYearAsync(NpgsqlConnection connection, Guid facultyId, short academicYear, List<Workload> workloads,
        CancellationToken ct)
    {
        if (workloads.FirstOrDefault()?.Closing is { } closing) return (new(closing.At, closing.By, []), true);
        var (problems, configured) = await FindProblemsAsync(connection, facultyId, academicYear, workloads, ct);
        return (new(null, null, problems), configured);
    }

    private async Task<(List<Workload> Workloads, List<(WorkloadPart Part, WorkloadItem Item)> Items)> CalculateAsync(
        NpgsqlConnection connection, NpgsqlCommand people, short academicYear, CancellationToken ct)
    {
        people.Parameters.AddWithValue("year", academicYear);
        var saved = await Sql.ReadAllAsync(people, ReadSaved, ct);
        var items = new List<(WorkloadPart Part, WorkloadItem Item)>();
        foreach (var source in sources.OrderBy(source => source.Part))
            items.AddRange((await source.ReadAsync(connection, IdsOf(saved), academicYear, ct)).Select(item => (source.Part, item)));
        var itemsOf = items.ToLookup(entry => entry.Item.LecturerId);
        return ([.. saved.Select(workload => workload.Closing is not null ? workload : Workload.Calculate(workload.Person, workload.Quota,
            itemsOf[workload.Person.Id].ToLookup(entry => entry.Part, entry => entry.Item)))], items);
    }

    private static Guid[] IdsOf(IEnumerable<Workload> workloads) => [.. workloads.Select(workload => workload.Person.Id)];

    private static Workload ReadSaved(NpgsqlDataReader reader) => new(
        new(reader.GetGuid(0), reader.GetString(1), Sql.ReadText(reader, 2), Sql.ReadValue<Guid>(reader, 3), Sql.ReadText(reader, 4)),
        new(Sql.ReadValue<decimal>(reader, 5), Sql.ReadValue<decimal>(reader, 6), Sql.ReadValue<decimal>(reader, 7)),
        new(Sql.ReadValue<decimal>(reader, 8), Sql.ReadValue<decimal>(reader, 9), Sql.ReadValue<decimal>(reader, 10)), [], [],
        reader.IsDBNull(11) ? null : new(reader.GetFieldValue<DateTimeOffset>(11), reader.GetString(12)));

    /// <summary>Every year has semesters 1 and 2. Until both were received, nobody knows when the year ends or what is taught in it.</summary>
    private static async Task<List<int>> FindMissingSemestersAsync(NpgsqlConnection connection, short academicYear, CancellationToken ct)
    {
        await using var command = new NpgsqlCommand("""
            SELECT number FROM generate_series(1,2) number
            WHERE NOT EXISTS (SELECT 1 FROM semesters WHERE code=@year::text || number::text) ORDER BY number
            """, connection);
        command.Parameters.AddWithValue("year", academicYear);
        return await Sql.ReadAllAsync(command, reader => reader.GetInt32(0), ct);
    }

    /// <summary>Without any approved number the hours are zero only because nobody has set the year up yet.</summary>
    private static async Task<bool> HasApprovedRuleAsync(NpgsqlConnection connection, Guid facultyId, short academicYear, CancellationToken ct)
    {
        await using var command = new NpgsqlCommand(
            "SELECT EXISTS (SELECT 1 FROM faculty_rules WHERE faculty_id=@faculty AND academic_year=@year AND approved_at IS NOT NULL AND code<>@target)", connection);
        command.Parameters.AddWithValue("target", RuleCodes.IndexedPaperTarget);
        command.Parameters.AddWithValue("faculty", facultyId);
        command.Parameters.AddWithValue("year", academicYear);
        return (bool)(await command.ExecuteScalarAsync(ct))!;
    }

    /// <summary>Returns the last day of the year when it is not over yet.</summary>
    private static async Task<DateOnly?> FindRunningYearEndAsync(NpgsqlConnection connection, short academicYear, CancellationToken ct)
    {
        await using var command = new NpgsqlCommand($"""
            SELECT max(ends_on) FROM semesters WHERE academic_year=@year
            HAVING max(ends_on)>={VietnamDate.Today}
            """, connection);
        command.Parameters.AddWithValue("year", academicYear);
        var ends = await Sql.ReadAllAsync(command, reader => reader.GetFieldValue<DateOnly>(0), ct);
        return ends.Count > 0 ? ends[0] : null;
    }
}
