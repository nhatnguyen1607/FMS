using Fms.Shared.Infrastructure;
using Fms.Shared.Interfaces;
using Npgsql;
using NpgsqlTypes;

namespace Fms.Catalog.Data;

/// <summary>
/// Saves the majors and programmes that the school sent. The courses and outcomes of a programme are complete lists: they replace
/// what the programme had. An outcome that changed or disappeared is retired and never deleted, because approved syllabuses point at it.
/// </summary>
internal sealed class CurriculumReceiver(IAuditLog audit)
{
    private sealed record PlannedCourse(Guid CourseId, string KnowledgeBlock, short? PlannedSemester);

    private sealed record Outcome(string Code, string Content);

    internal async Task ReceiveMajorsAsync(SchoolDelivery delivery, CancellationToken ct)
    {
        var problems = new List<string>();
        foreach (var major in delivery.Data.Majors) await SaveMajorAsync(delivery, major, problems, ct);
        SchoolDataException.ThrowIfAny(problems);
    }

    /// <summary>Needs the courses, because programmes list them by code.</summary>
    internal async Task ReceiveProgramsAsync(SchoolDelivery delivery, CancellationToken ct)
    {
        var problems = new List<string>();
        foreach (var program in delivery.Data.Programs) await SaveProgramAsync(delivery, program, problems, ct);
        foreach (var courses in delivery.Data.ProgramCourses.GroupBy(course => course.ProgramCode))
            await SaveCoursesAsync(delivery, courses.Key, [.. courses], problems, ct);
        foreach (var outcomes in delivery.Data.ProgramOutcomes.GroupBy(outcome => outcome.ProgramCode))
            await SaveOutcomesAsync(delivery, outcomes.Key, [.. outcomes], problems, ct);
        await CheckCohortsAsync(delivery, problems, ct);
        SchoolDataException.ThrowIfAny(problems);
    }

    private async Task SaveMajorAsync(SchoolDelivery delivery, SchoolMajor major, List<string> problems, CancellationToken ct)
    {
        if (await FindIdAsync(delivery, "faculties", major.FacultyCode, ct) is not { } facultyId)
        {
            problems.Add($"{major.Origin}: không có Khoa mang mã {major.FacultyCode}.");
            return;
        }
        await using var find = delivery.CreateCommand("""
            SELECT EXISTS (SELECT 1 FROM majors WHERE code=@code AND faculty_id<>@faculty),
                EXISTS (SELECT 1 FROM majors WHERE code<>@code AND faculty_id=@faculty AND lower(name)=lower(@name))
            """);
        AddMajor(find, major, facultyId);
        var (movesFaculty, nameIsTaken) = (await Sql.ReadAllAsync(find, reader => (reader.GetBoolean(0), reader.GetBoolean(1)), ct)).Single();
        if (movesFaculty) problems.Add($"{major.Origin}: ngành {major.Code} đang thuộc Khoa khác. FMS không tự chuyển ngành sang Khoa mới.");
        if (nameIsTaken) problems.Add($"{major.Origin}: tên này đang thuộc một ngành có mã khác.");
        if (movesFaculty || nameIsTaken) return;

        await using var save = delivery.CreateCommand("""
            INSERT INTO majors (faculty_id, code, name) VALUES (@faculty, @code, @name)
            ON CONFLICT (code) DO UPDATE SET name=EXCLUDED.name, updated_at = now() WHERE majors.name<>EXCLUDED.name
            RETURNING id
            """);
        AddMajor(save, major, facultyId);
        if (await save.ExecuteScalarAsync(ct) is Guid id)
            await RecordAsync(delivery, "major.received", "majors", id, null, new { facultyId, major.Code, major.Name }, ct);
    }

    private static void AddMajor(NpgsqlCommand command, SchoolMajor major, Guid facultyId)
    {
        command.Parameters.AddWithValue("faculty", facultyId);
        command.Parameters.AddWithValue("code", major.Code);
        command.Parameters.AddWithValue("name", major.Name);
    }

    private async Task SaveProgramAsync(SchoolDelivery delivery, SchoolProgram program, List<string> problems, CancellationToken ct)
    {
        if (await FindIdAsync(delivery, "majors", program.MajorCode, ct) is not { } majorId)
        {
            problems.Add($"{program.Origin}: không có ngành mang mã {program.MajorCode}.");
            return;
        }
        await using var find = delivery.CreateCommand("SELECT EXISTS (SELECT 1 FROM programs WHERE code=@code AND major_id<>@major)");
        find.Parameters.AddWithValue("code", program.Code);
        find.Parameters.AddWithValue("major", majorId);
        if (await find.ExecuteScalarAsync(ct) is true)
        {
            problems.Add($"{program.Origin}: chương trình {program.Code} đang thuộc ngành khác. FMS không tự chuyển chương trình sang ngành mới.");
            return;
        }

        await using var save = delivery.CreateCommand("""
            INSERT INTO programs (major_id, code, name, first_cohort) VALUES (@major, @code, @name, @cohort)
            ON CONFLICT (code) DO UPDATE SET name=EXCLUDED.name, first_cohort=EXCLUDED.first_cohort, updated_at = now()
            WHERE (programs.name,programs.first_cohort) IS DISTINCT FROM (EXCLUDED.name,EXCLUDED.first_cohort)
            RETURNING id
            """);
        save.Parameters.AddWithValue("major", majorId);
        save.Parameters.AddWithValue("code", program.Code);
        save.Parameters.AddWithValue("name", program.Name);
        save.Parameters.AddWithValue("cohort", program.FirstCohort);
        if (await save.ExecuteScalarAsync(ct) is Guid id)
            await RecordAsync(delivery, "program.received", "programs", id, null, new { majorId, program.Code, program.Name, program.FirstCohort }, ct);
    }

    private async Task SaveCoursesAsync(SchoolDelivery delivery, string programCode, IReadOnlyList<SchoolProgramCourse> rows,
        List<string> problems, CancellationToken ct)
    {
        if (await FindIdAsync(delivery, "programs", programCode, ct) is not { } programId)
        {
            problems.Add($"{rows[0].Origin}: không có chương trình mang mã {programCode}.");
            return;
        }
        var sent = new List<PlannedCourse>();
        foreach (var row in rows)
        {
            if (await FindIdAsync(delivery, "courses", row.CourseCode, ct) is { } courseId) sent.Add(new(courseId, row.KnowledgeBlock, row.PlannedSemester));
            else problems.Add($"{row.Origin}: không có học phần mang mã {row.CourseCode}.");
        }
        if (sent.Count < rows.Count) return;

        await using var find = delivery.CreateCommand("SELECT course_id,knowledge_block,planned_semester FROM program_courses WHERE program_id=@program");
        find.Parameters.AddWithValue("program", programId);
        var old = await Sql.ReadAllAsync(find, reader => new PlannedCourse(reader.GetGuid(0), reader.GetString(1), Sql.ReadValue<short>(reader, 2)), ct);
        if (old.ToHashSet().SetEquals(sent)) return;

        await using var save = delivery.CreateCommand("""
            DELETE FROM program_courses WHERE program_id=@program AND course_id<>ALL(@courses);
            INSERT INTO program_courses (program_id, course_id, knowledge_block, planned_semester)
            SELECT @program,course_id,block,semester FROM unnest(@courses,@blocks,@semesters) sent (course_id,block,semester)
            ON CONFLICT (program_id, course_id) DO UPDATE
            SET knowledge_block=EXCLUDED.knowledge_block, planned_semester=EXCLUDED.planned_semester
            """);
        save.Parameters.AddWithValue("program", programId);
        save.Parameters.AddWithValue("courses", sent.Select(course => course.CourseId).ToArray());
        save.Parameters.AddWithValue("blocks", sent.Select(course => course.KnowledgeBlock).ToArray());
        save.Parameters.AddWithValue("semesters", NpgsqlDbType.Array | NpgsqlDbType.Smallint, sent.Select(course => course.PlannedSemester).ToArray());
        await save.ExecuteNonQueryAsync(ct);
        await RecordAsync(delivery, "program.courses_received", "programs", programId, old, sent, ct);
    }

    private async Task SaveOutcomesAsync(SchoolDelivery delivery, string programCode, IReadOnlyList<SchoolProgramOutcome> rows,
        List<string> problems, CancellationToken ct)
    {
        if (await FindIdAsync(delivery, "programs", programCode, ct) is not { } programId)
        {
            problems.Add($"{rows[0].Origin}: không có chương trình mang mã {programCode}.");
            return;
        }
        var sent = rows.Select(row => new Outcome(row.Code, row.Content)).ToList();
        await using var find = delivery.CreateCommand("SELECT code,content FROM program_outcomes WHERE program_id=@program AND retired_at IS NULL");
        find.Parameters.AddWithValue("program", programId);
        var old = await Sql.ReadAllAsync(find, reader => new Outcome(reader.GetString(0), reader.GetString(1)), ct);
        if (old.ToHashSet().SetEquals(sent)) return;

        // An outcome that comes back with the same text is the old row again, so the syllabuses that point at it are right again.
        await using var save = delivery.CreateCommand("""
            UPDATE program_outcomes o SET retired_at = now() WHERE program_id=@program AND retired_at IS NULL
                AND NOT EXISTS (SELECT 1 FROM unnest(@codes,@contents) sent (code,content) WHERE sent.code=o.code AND sent.content=o.content);
            INSERT INTO program_outcomes (program_id, code, content) SELECT @program,code,content FROM unnest(@codes,@contents) sent (code,content)
            ON CONFLICT ON CONSTRAINT program_outcomes_text DO UPDATE SET retired_at=NULL
            """);
        save.Parameters.AddWithValue("program", programId);
        save.Parameters.AddWithValue("codes", sent.Select(outcome => outcome.Code).ToArray());
        save.Parameters.AddWithValue("contents", sent.Select(outcome => outcome.Content).ToArray());
        await save.ExecuteNonQueryAsync(ct);
        await RecordAsync(delivery, "program.outcomes_received", "programs", programId, old, sent, ct);
    }

    /// <summary>Compares with the programmes that FMS already had, so only a row of this delivery can cause the problem.</summary>
    private static async Task CheckCohortsAsync(SchoolDelivery delivery, List<string> problems, CancellationToken ct)
    {
        await using var command = delivery.CreateCommand("""
            SELECT m.code,p.first_cohort,array_agg(p.code ORDER BY p.code) FROM programs p JOIN majors m ON m.id=p.major_id
            GROUP BY m.code,p.first_cohort HAVING count(*)>1 ORDER BY m.code,p.first_cohort
            """);
        var clashes = await Sql.ReadAllAsync(command, reader => (Major: reader.GetString(0), Cohort: reader.GetInt16(1), Programs: reader.GetFieldValue<string[]>(2)), ct);
        foreach (var (major, cohort, programs) in clashes)
        {
            var origin = delivery.Data.Programs.Last(program => programs.Contains(program.Code)).Origin;
            problems.Add($"{origin}: ngành {major} có hai chương trình cùng áp dụng từ khóa {cohort} ({string.Join(", ", programs)}).");
        }
    }

    private static async Task<Guid?> FindIdAsync(SchoolDelivery delivery, string table, string code, CancellationToken ct)
    {
        await using var command = delivery.CreateCommand($"SELECT id FROM {table} WHERE code=@code");
        command.Parameters.AddWithValue("code", code);
        return await command.ExecuteScalarAsync(ct) as Guid?;
    }

    private Task RecordAsync(SchoolDelivery delivery, string action, string table, Guid id, object? old, object next, CancellationToken ct) =>
        audit.RecordAsync(delivery.Connection, delivery.Transaction, new(Actor.System, action, table, id, old, next), ct);
}
