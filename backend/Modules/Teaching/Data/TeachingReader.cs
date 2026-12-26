using Fms.Shared.Infrastructure;
using Fms.Teaching.Models;
using Npgsql;
using NpgsqlTypes;

namespace Fms.Teaching.Data;

/// <summary>Reads plans, sections, suggestions and personal timetables.</summary>
internal sealed class TeachingReader(NpgsqlDataSource database, HoursKeeper hours)
{
    private const string Overdue = $"(p.status='{PlanStatus.Proposed}' AND coalesce(submission.created_at < {ReviewSql.Cutoff},false))";

    private static readonly string Plans = $"""
        FROM teaching_plans p JOIN departments d ON d.id=p.department_id JOIN faculties f ON f.id=d.faculty_id
        JOIN semesters sem ON sem.id=p.semester_id LEFT JOIN users reviewer ON reviewer.id=p.reviewed_by
        {ReviewSql.LatestSubmission("teaching_plans", "teaching_plan.submitted", "p.id")}
        WHERE {TeachingSql.PlanInScope}
        """;

    private static readonly string MatchingPlans = $"""
        {Plans} AND (@semester IS NULL OR p.semester_id=@semester) AND (@faculty IS NULL OR d.faculty_id=@faculty)
        AND (@department IS NULL OR d.id=@department) AND (@status IS NULL OR p.status=@status) AND (NOT @overdue OR {Overdue})
        """;

    private const string PlanColumns = $"""
        p.id,p.status,d.id,d.name,f.id,f.name,sem.id,sem.code,sem.academic_year,submission.full_name,submission.created_at,
        reviewer.full_name,p.reviewed_at,p.review_note,{Overdue},p.updated_at
        """;

    private const string SectionColumns = $"""
        s.id,s.class_code,s.student_count,s.language,s.class_type,c.id,c.code,c.name,c.credits,c.major_id,m.name,{TeachingSql.Sessions},
        a.converted_hours
        """;

    internal async Task<PlanPage> FindPlansAsync(PlanFilter filter, PlanScope scope, CancellationToken ct)
    {
        await using var connection = await database.OpenConnectionAsync(ct);
        var (headers, total) = await ReadPageAsync(connection, filter, scope, ct);
        var sections = await ReadSectionsAsync(connection, headers, scope, ct);
        var changes = await SchoolChanges.FindAsync(connection, [.. headers.Select(plan => plan.Id)], ct);
        return new([.. headers.Select(plan => new PlanSummary(plan, AddUp(sections[plan.Id], changes[plan.Id].Count())))], total, filter.Page, filter.PageSize);
    }

    /// <summary>Returns null when there is no such plan in the scope.</summary>
    internal async Task<PlanDetail?> FindPlanAsync(Guid planId, PlanScope scope, CancellationToken ct)
    {
        await using var connection = await database.OpenConnectionAsync(ct);
        if (await ReadPlanAsync(connection, planId, scope, ct) is not { } plan) return null;
        var sections = (await ReadSectionsAsync(connection, [plan], scope, ct))[plan.Id].ToList();
        var changes = await SchoolChanges.FindAsync(connection, plan.Id, ct);
        return new(plan, AddUp(sections, changes.Count), PlanActions.For(scope, plan.Status), sections, changes);
    }

    /// <summary>The lecturers of the faculty, best choice first. Null when there is no such section in the scope.</summary>
    internal async Task<List<Candidate>?> FindCandidatesAsync(Guid sectionId, PlanScope scope, CancellationToken ct)
    {
        await using var connection = await database.OpenConnectionAsync(ct);
        if (await FindTargetAsync(connection, sectionId, scope, ct) is not { } target) return null;
        var people = await ReadEligiblePeopleAsync(connection, target.PlanId, ct);
        var ids = people.Select(person => person.Id).ToArray();
        var loads = await hours.ReadLoadsAsync(connection, ids, target.AcademicYear, ct);
        var clashes = await TeachingSql.FindClashesAsync(connection, sectionId, target.SemesterId, ids, ct);
        return [.. people
            .Select(person =>
            {
                var load = loads[person.Id];
                var visible = scope.SeesMissingHours(person.InDepartment);
                return new Candidate(person.Id, person.Name, person.InDepartment, MajorFit.Compare(target.MajorId, load.MajorIds),
                    visible, visible ? load.MissingHours : null, clashes.GetValueOrDefault(person.Id));
            })
            .OrderBy(candidate => candidate.Clash is not null)
            .ThenBy(candidate => candidate.MajorFit == MajorFit.Mismatch)
            .ThenByDescending(candidate => candidate.InDepartment)
            .ThenByDescending(candidate => candidate.MissingHours)];
    }

    internal async Task<OwnTeaching?> FindOwnAsync(Guid lecturerId, Guid semesterId, CancellationToken ct)
    {
        await using var connection = await database.OpenConnectionAsync(ct);
        if (await FindAcademicYearAsync(connection, semesterId, ct) is not { } year) return null;
        var load = (await hours.ReadLoadsAsync(connection, [lecturerId], year, ct))[lecturerId];
        return new(await ReadOwnSectionsAsync(connection, lecturerId, semesterId, ct), load.Quota, load.Hours, load.MissingHours);
    }

    private static PlanTotals AddUp(IEnumerable<Section> all, int schoolChanges)
    {
        var sections = all.ToList();
        var assigned = sections.Where(section => section.Lecturer is not null).ToList();
        return new(sections.Count, sections.Count - assigned.Count, assigned.Select(section => section.Lecturer!.Id).Distinct().Count(),
            sections.Sum(section => section.StudentCount),
            assigned.Any(section => section.ConvertedHours is null) ? null : assigned.Sum(section => section.ConvertedHours!.Value),
            sections.Sum(section => section.WarningCount), schoolChanges);
    }

    private static async Task<(List<PlanHeader> Plans, int Total)> ReadPageAsync(NpgsqlConnection connection, PlanFilter filter,
        PlanScope scope, CancellationToken ct)
    {
        await using var command = new NpgsqlCommand($"""
            SELECT count(*)::int {MatchingPlans};
            SELECT {PlanColumns} {MatchingPlans}
            ORDER BY CASE WHEN @overdue OR @status='{PlanStatus.Proposed}' THEN submission.created_at END,
                sem.code DESC,f.name,d.name,p.id LIMIT @size OFFSET @skip
            """, connection);
        TeachingSql.AddScope(command, scope);
        TeachingSql.AddId(command, "semester", filter.SemesterId);
        TeachingSql.AddId(command, "faculty", filter.FacultyId);
        TeachingSql.AddId(command, "department", filter.DepartmentId);
        command.Parameters.AddWithValue("status", NpgsqlDbType.Text, (object?)filter.Status ?? DBNull.Value);
        command.Parameters.AddWithValue("overdue", filter.Overdue);
        command.Parameters.AddWithValue("size", filter.PageSize);
        command.Parameters.AddWithValue("skip", (filter.Page - 1L) * filter.PageSize);
        await using var reader = await command.ExecuteReaderAsync(ct);
        await reader.ReadAsync(ct);
        var total = reader.GetInt32(0);
        await reader.NextResultAsync(ct);
        var plans = new List<PlanHeader>();
        while (await reader.ReadAsync(ct)) plans.Add(ReadHeader(reader));
        return (plans, total);
    }

    private static async Task<PlanHeader?> ReadPlanAsync(NpgsqlConnection connection, Guid planId, PlanScope scope, CancellationToken ct)
    {
        await using var command = new NpgsqlCommand($"SELECT {PlanColumns} {Plans} AND p.id=@id", connection);
        command.Parameters.AddWithValue("id", planId);
        TeachingSql.AddScope(command, scope);
        await using var reader = await command.ExecuteReaderAsync(ct);
        return await reader.ReadAsync(ct) ? ReadHeader(reader) : null;
    }

    private async Task<ILookup<Guid, Section>> ReadSectionsAsync(NpgsqlConnection connection, IReadOnlyCollection<PlanHeader> plans,
        PlanScope scope, CancellationToken ct)
    {
        Guid[] planIds = [.. plans.Select(plan => plan.Id)];
        var rows = await ReadSectionRowsAsync(connection, planIds, ct);
        var clashes = await TeachingSql.FindClashesAsync(connection, planIds, ct);
        var yearOf = plans.ToDictionary(plan => plan.Id, plan => plan.AcademicYear);
        var loads = new Dictionary<(short Year, Guid Lecturer), LecturerLoad>();
        foreach (var year in rows.Where(row => row.LecturerId is not null).GroupBy(row => yearOf[row.PlanId]))
        {
            var lecturers = year.Select(row => row.LecturerId!.Value).Distinct().ToArray();
            foreach (var (lecturer, load) in await hours.ReadLoadsAsync(connection, lecturers, year.Key, ct))
                loads.Add((year.Key, lecturer), load);
        }
        return rows.ToLookup(row => row.PlanId, row => row.LecturerId is not { } lecturer
            ? row.Section
            : row.Section with { Lecturer = Describe(row, loads[(yearOf[row.PlanId], lecturer)], clashes.GetValueOrDefault(row.Section.Id), scope) });
    }

    private static SectionLecturer Describe(SectionRow row, LecturerLoad load, Clash? clash, PlanScope scope)
    {
        var visible = scope.SeesMissingHours(row.InDepartment);
        return new(row.LecturerId!.Value, row.LecturerName!, row.InDepartment, MajorFit.Compare(row.Section.Course.MajorId, load.MajorIds),
            load.Overloaded, row.OverloadReason, visible, visible ? load.MissingHours : null, clash);
    }

    private sealed record SectionRow(Guid PlanId, Section Section, Guid? LecturerId, string? LecturerName, bool InDepartment,
        string? OverloadReason);

    private static async Task<List<SectionRow>> ReadSectionRowsAsync(NpgsqlConnection connection, Guid[] planIds, CancellationToken ct)
    {
        await using var command = new NpgsqlCommand($"""
            SELECT {SectionColumns},p.id,u.id,u.full_name,u.id IS NOT NULL AND {TeachingSql.PersonInDepartment},a.overload_reason
            FROM course_sections s JOIN teaching_plans p ON p.id=s.plan_id
            JOIN courses c ON c.id=s.course_id LEFT JOIN majors m ON m.id=c.major_id
            LEFT JOIN teaching_assignments a ON a.section_id=s.id AND a.teaching_role='MAIN' LEFT JOIN users u ON u.id=a.lecturer_id
            WHERE p.id=ANY(@plans) ORDER BY s.class_code
            """, connection);
        command.Parameters.AddWithValue("plans", planIds);
        await using var reader = await command.ExecuteReaderAsync(ct);
        var rows = new List<SectionRow>();
        while (await reader.ReadAsync(ct))
            rows.Add(new(reader.GetGuid(13),
                new(reader.GetGuid(0), reader.GetString(1), reader.GetInt32(2), reader.GetString(3), reader.GetString(4), ReadCourse(reader),
                    TeachingSql.ReadSessions(reader, 11), TeachingSql.ReadNumber(reader, 12), null),
                TeachingSql.ReadId(reader, 14), TeachingSql.ReadText(reader, 15), !reader.IsDBNull(16) && reader.GetBoolean(16),
                TeachingSql.ReadText(reader, 17)));
        return rows;
    }

    private static async Task<(Guid PlanId, Guid SemesterId, short AcademicYear, Guid? MajorId)?> FindTargetAsync(
        NpgsqlConnection connection, Guid sectionId, PlanScope scope, CancellationToken ct)
    {
        await using var command = new NpgsqlCommand($"""
            SELECT p.id,p.semester_id,sem.academic_year,c.major_id FROM course_sections s JOIN courses c ON c.id=s.course_id
            JOIN teaching_plans p ON p.id=s.plan_id JOIN departments d ON d.id=p.department_id JOIN semesters sem ON sem.id=p.semester_id
            WHERE s.id=@id AND {TeachingSql.PlanInScope}
            """, connection);
        command.Parameters.AddWithValue("id", sectionId);
        TeachingSql.AddScope(command, scope);
        await using var reader = await command.ExecuteReaderAsync(ct);
        return await reader.ReadAsync(ct)
            ? (reader.GetGuid(0), reader.GetGuid(1), reader.GetInt16(2), TeachingSql.ReadId(reader, 3))
            : null;
    }

    private static async Task<List<(Guid Id, string Name, bool InDepartment)>> ReadEligiblePeopleAsync(NpgsqlConnection connection,
        Guid planId, CancellationToken ct)
    {
        await using var command = new NpgsqlCommand($"""
            SELECT u.id,u.full_name,{TeachingSql.PersonInDepartment}
            FROM teaching_plans p JOIN departments d ON d.id=p.department_id JOIN users u ON {AssignmentStore.CanTeach}
            WHERE p.id=@plan ORDER BY u.full_name,u.id
            """, connection);
        command.Parameters.AddWithValue("plan", planId);
        await using var reader = await command.ExecuteReaderAsync(ct);
        var people = new List<(Guid, string, bool)>();
        while (await reader.ReadAsync(ct))
            people.Add((reader.GetGuid(0), reader.GetString(1), !reader.IsDBNull(2) && reader.GetBoolean(2)));
        return people;
    }

    private static async Task<short?> FindAcademicYearAsync(NpgsqlConnection connection, Guid semesterId, CancellationToken ct)
    {
        await using var command = new NpgsqlCommand("SELECT academic_year FROM semesters WHERE id=@id", connection);
        command.Parameters.AddWithValue("id", semesterId);
        return await command.ExecuteScalarAsync(ct) as short?;
    }

    private static async Task<List<OwnSection>> ReadOwnSectionsAsync(NpgsqlConnection connection, Guid lecturerId, Guid semesterId,
        CancellationToken ct)
    {
        await using var command = new NpgsqlCommand($"""
            SELECT {SectionColumns},d.name,p.status
            FROM teaching_assignments a JOIN course_sections s ON s.id=a.section_id JOIN teaching_plans p ON p.id=s.plan_id
            JOIN departments d ON d.id=p.department_id JOIN courses c ON c.id=s.course_id LEFT JOIN majors m ON m.id=c.major_id
            WHERE a.lecturer_id=@lecturer AND p.semester_id=@semester ORDER BY s.class_code,s.id
            """, connection);
        command.Parameters.AddWithValue("lecturer", lecturerId);
        command.Parameters.AddWithValue("semester", semesterId);
        await using var reader = await command.ExecuteReaderAsync(ct);
        var sections = new List<OwnSection>();
        while (await reader.ReadAsync(ct))
            sections.Add(new(reader.GetGuid(0), reader.GetString(1), reader.GetInt32(2), reader.GetString(3), reader.GetString(4),
                ReadCourse(reader), TeachingSql.ReadSessions(reader, 11), TeachingSql.ReadNumber(reader, 12), reader.GetString(13),
                reader.GetString(14)));
        return sections;
    }

    private static SectionCourse ReadCourse(NpgsqlDataReader reader) =>
        new(reader.GetGuid(5), reader.GetString(6), reader.GetString(7), reader.GetInt16(8), TeachingSql.ReadId(reader, 9),
            TeachingSql.ReadText(reader, 10));

    private static PlanHeader ReadHeader(NpgsqlDataReader reader) =>
        new(reader.GetGuid(0), reader.GetString(1), reader.GetGuid(2), reader.GetString(3), reader.GetGuid(4), reader.GetString(5),
            reader.GetGuid(6), reader.GetString(7), reader.GetInt16(8), TeachingSql.ReadText(reader, 9), ReadTime(reader, 10),
            TeachingSql.ReadText(reader, 11), ReadTime(reader, 12), TeachingSql.ReadText(reader, 13), reader.GetBoolean(14),
            reader.GetFieldValue<DateTimeOffset>(15));

    private static DateTime? ReadTime(NpgsqlDataReader reader, int index) => reader.IsDBNull(index) ? null : reader.GetDateTime(index);
}
