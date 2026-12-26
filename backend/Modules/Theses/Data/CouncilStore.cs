using Fms.Shared.Http;
using Fms.Shared.Infrastructure;
using Fms.Shared.Interfaces;
using Fms.Theses.Models;
using Npgsql;

namespace Fms.Theses.Data;

/// <summary>Creates councils and moves them from one status to the next. Callers check the role first.</summary>
internal sealed class CouncilStore(ThesisChanges changes)
{
    private const string UniqueName = "thesis_councils_name";

    private static readonly Refusal NameTaken = new(409, "Bộ môn đã có hội đồng trùng tên trong học kỳ này.");
    private static readonly Refusal Moved = new(409, "Hội đồng vừa chuyển sang trạng thái khác. Hãy tải lại trang trước khi thao tác tiếp.");

    private sealed record LockedCouncil(Guid Id, string Status, Guid DepartmentId, Guid FacultyId, Guid SemesterId, DateTimeOffset Version);

    internal async Task<(Guid? Id, Refusal? Refusal)> CreateAsync(Guid semesterId, CouncilContent content, ThesisScope scope, Actor actor,
        CancellationToken ct)
    {
        await using var change = await changes.StartAsync(actor, ct);
        if (await FindYearAsync(change, semesterId) is not { } year) return (null, new(400, "Hãy chọn một học kỳ có trong danh sách."));
        if (await changes.IsYearClosedAsync(change, year, scope.FacultyId!.Value)) return (null, ThesisChanges.ClosedYear);
        await using var command = change.CreateCommand("""
            INSERT INTO thesis_councils (department_id, semester_id, name, defends_at, room)
            VALUES (@department,@semester,@name,@defends_at,@room) RETURNING id
            """);
        command.Parameters.AddWithValue("department", scope.DepartmentId!.Value);
        command.Parameters.AddWithValue("semester", semesterId);
        AddContent(command, content);
        try
        {
            var id = (Guid)(await command.ExecuteScalarAsync(ct))!;
            var council = new LockedCouncil(id, CouncilStatus.Draft, scope.DepartmentId.Value, scope.FacultyId.Value, semesterId, default);
            if (await SavePartsAsync(change, council, content) is { } refusal) return (null, refusal);
            await change.RecordAsync("thesis_council.created", "thesis_councils", id, null, new { semesterId, scope.DepartmentId, content });
            await change.CommitAsync();
            return (id, null);
        }
        catch (PostgresException problem) when (problem.ConstraintName == UniqueName)
        {
            return (null, NameTaken);
        }
    }

    internal async Task<Refusal?> EditAsync(Guid councilId, CouncilContent content, VersionCheck version, ThesisScope scope, Actor actor,
        CancellationToken ct)
    {
        await using var change = await changes.StartAsync(actor, ct);
        var isClosed = await IsYearClosedAsync(change, councilId);
        if (await LockAsync(change, councilId, scope) is not { } council) return Missing.Council;
        if (!scope.Leads(council.DepartmentId)) return Refusal.NotAllowed;
        if (isClosed) return ThesisChanges.ClosedYear;
        if (!CouncilStatus.CanBeEdited(council.Status)) return new(409, "Hội đồng đã gửi duyệt nên không sửa được.");
        if (version.Read != council.Version) return Refusal.Outdated;

        var old = await ReadContentAsync(change, councilId);
        await using var command = change.CreateCommand("""
            UPDATE thesis_councils SET name=@name, defends_at=@defends_at, room=@room, updated_at = clock_timestamp() WHERE id=@id
            """);
        command.Parameters.AddWithValue("id", councilId);
        AddContent(command, content);
        try
        {
            await command.ExecuteNonQueryAsync(ct);
        }
        catch (PostgresException problem) when (problem.ConstraintName == UniqueName)
        {
            return NameTaken;
        }
        if (await SavePartsAsync(change, council, content) is { } refusal) return refusal;
        await change.RecordAsync("thesis_council.changed", "thesis_councils", councilId, old, content);
        await change.CommitAsync();
        return null;
    }

    internal Task<Refusal?> SubmitAsync(Guid councilId, VersionCheck version, ThesisScope scope, Actor actor, CancellationToken ct) =>
        MoveAsync(councilId, version, new(CouncilStatus.CanBeEdited, CouncilStatus.Proposed, "thesis_council.submitted", null, Reviewed: false),
            scope, actor, ct, CheckReadyAsync);

    internal Task<Refusal?> ApproveAsync(Guid councilId, VersionCheck version, ThesisScope scope, Actor actor, CancellationToken ct) =>
        MoveAsync(councilId, version, new(status => status == CouncilStatus.Proposed, CouncilStatus.Approved, "thesis_council.approved", null),
            scope, actor, ct, CheckReadyAsync);

    internal Task<Refusal?> RejectAsync(Guid councilId, string reason, VersionCheck version, ThesisScope scope, Actor actor, CancellationToken ct) =>
        MoveAsync(councilId, version, new(status => status == CouncilStatus.Proposed, CouncilStatus.Rejected, "thesis_council.rejected", reason),
            scope, actor, ct);

    internal Task<Refusal?> ReopenAsync(Guid councilId, string reason, VersionCheck version, ThesisScope scope, Actor actor, CancellationToken ct) =>
        MoveAsync(councilId, version, new(status => status == CouncilStatus.Approved, CouncilStatus.Draft, "thesis_council.reopened", reason),
            scope, actor, ct, CheckUnscoredAsync);

    private sealed record Move(Func<string, bool> From, string To, string Action, string? Note, bool Reviewed = true);

    private async Task<Refusal?> MoveAsync(Guid councilId, VersionCheck version, Move move, ThesisScope scope, Actor actor, CancellationToken ct,
        Func<Change, Guid, Task<Refusal?>>? check = null)
    {
        await using var change = await changes.StartAsync(actor, ct);
        var isClosed = await IsYearClosedAsync(change, councilId);
        if (await LockAsync(change, councilId, scope) is not { } council) return Missing.Council;
        if (!(move.Reviewed ? scope.CanReview : scope.Leads(council.DepartmentId))) return Refusal.NotAllowed;
        if (isClosed) return ThesisChanges.ClosedYear;
        if (!move.From(council.Status)) return Moved;
        if (version.Read != council.Version) return Refusal.Outdated;
        if (check is not null && await check(change, councilId) is { } refusal) return refusal;

        await SaveStatusAsync(change, councilId, move);
        await change.RecordAsync(move.Action, "thesis_councils", councilId, new { status = council.Status }, new { status = move.To, note = move.Note });
        var people = move.Reviewed
            ? await change.FindPeopleAsync(Change.HeadsOfDepartment, council.DepartmentId)
            : await change.FindPeopleAsync(Change.DeansOfFaculty, council.FacultyId);
        if (move.To == CouncilStatus.Approved) people.AddRange((await ReadContentAsync(change, councilId)).Members.Select(member => member.LecturerId));
        await change.NotifyAsync(move.Action, "thesis_councils", councilId, people);
        await change.CommitAsync();
        return null;
    }

    private static async Task SaveStatusAsync(Change change, Guid councilId, Move move)
    {
        await using var command = change.CreateCommand("""
            UPDATE thesis_councils SET status=@status, reviewed_by=@reviewer,
                reviewed_at=CASE WHEN @reviewer IS NULL THEN NULL ELSE now() END, review_note=@note, updated_at = clock_timestamp()
            WHERE id=@id
            """);
        command.Parameters.AddWithValue("id", councilId);
        command.Parameters.AddWithValue("status", move.To);
        Sql.AddId(command, "reviewer", move.Reviewed ? change.ActorId : null);
        Sql.AddText(command, "note", move.Note);
        await command.ExecuteNonQueryAsync(change.Ct);
    }

    private static async Task<short?> FindYearAsync(Change change, Guid semesterId)
    {
        await using var command = change.CreateCommand("SELECT academic_year FROM semesters WHERE id=@id");
        command.Parameters.AddWithValue("id", semesterId);
        return await command.ExecuteScalarAsync(change.Ct) as short?;
    }

    /// <summary>Comes before the lock of the council, so that a change never waits for somebody who is closing the year.</summary>
    private async Task<bool> IsYearClosedAsync(Change change, Guid councilId)
    {
        await using var command = change.CreateCommand("""
            SELECT sem.academic_year,d.faculty_id FROM thesis_councils c JOIN departments d ON d.id=c.department_id
            JOIN semesters sem ON sem.id=c.semester_id WHERE c.id=@id
            """);
        command.Parameters.AddWithValue("id", councilId);
        var found = await Sql.ReadAllAsync(command, reader => (Year: reader.GetInt16(0), Faculty: reader.GetGuid(1)), change.Ct);
        return found.Count > 0 && await changes.IsYearClosedAsync(change, found[0].Year, found[0].Faculty);
    }

    /// <summary>Returns null when there is no such council in the scope.</summary>
    private static async Task<LockedCouncil?> LockAsync(Change change, Guid councilId, ThesisScope scope)
    {
        await using var command = change.CreateCommand($"""
            SELECT c.id,c.status,c.department_id,d.faculty_id,c.semester_id,c.updated_at FROM thesis_councils c
            JOIN departments d ON d.id=c.department_id WHERE c.id=@id AND {ThesesSql.CouncilInScope} FOR UPDATE OF c
            """);
        command.Parameters.AddWithValue("id", councilId);
        ThesesSql.AddScope(command, scope);
        return (await Sql.ReadAllAsync(command, reader => new LockedCouncil(reader.GetGuid(0), reader.GetString(1), reader.GetGuid(2),
            reader.GetGuid(3), reader.GetGuid(4), reader.GetFieldValue<DateTimeOffset>(5)), change.Ct)).SingleOrDefault();
    }

    /// <summary>Replaces the members and the theses.</summary>
    private static async Task<Refusal?> SavePartsAsync(Change change, LockedCouncil council, CouncilContent content)
    {
        var lecturers = content.Members.Select(member => member.LecturerId).ToArray();
        if (!await RegistrationStore.CanTeachAsync(change, council.FacultyId, lecturers))
            return new(400, "Thành viên hội đồng phải là giảng viên đang hoạt động trong Khoa.");
        if (await CountJoinableAsync(change, council, content.ThesisIds) != content.ThesisIds.Length)
            return new(409, "Có khóa luận chưa đạt điều kiện bảo vệ hoặc đã thuộc hội đồng khác. Hãy tải lại trang.");

        await using var members = change.CreateCommand(
            "DELETE FROM thesis_council_members WHERE council_id=@id AND lecturer_id<>ALL(@lecturers)");
        members.Parameters.AddWithValue("id", council.Id);
        members.Parameters.AddWithValue("lecturers", lecturers);
        await members.ExecuteNonQueryAsync(change.Ct);
        await SaveRolesAsync(change, council.Id, content.Members);

        await using var theses = change.CreateCommand("""
            UPDATE theses SET council_id=CASE WHEN id=ANY(@theses) THEN @id END, updated_at = clock_timestamp()
            WHERE (council_id=@id AND id<>ALL(@theses)) OR (id=ANY(@theses) AND council_id IS DISTINCT FROM @id)
            """);
        theses.Parameters.AddWithValue("id", council.Id);
        theses.Parameters.AddWithValue("theses", content.ThesisIds);
        await theses.ExecuteNonQueryAsync(change.Ct);
        return null;
    }

    /// <summary>Everybody becomes a plain member first, because only one person at a time can be the chair or the secretary.</summary>
    private static async Task SaveRolesAsync(Change change, Guid councilId, MemberContent[] members)
    {
        await using (var reset = change.CreateCommand(
            $"UPDATE thesis_council_members SET role='{CouncilRole.Member}', updated_at = now() WHERE council_id=@id AND role<>'{CouncilRole.Member}'"))
        {
            reset.Parameters.AddWithValue("id", councilId);
            await reset.ExecuteNonQueryAsync(change.Ct);
        }
        await using var command = change.CreateCommand("""
            INSERT INTO thesis_council_members (council_id, lecturer_id, role)
            SELECT @id, lecturer, role FROM unnest(@lecturers::uuid[], @roles::text[]) AS member (lecturer, role)
            ON CONFLICT (council_id, lecturer_id) DO UPDATE SET role=EXCLUDED.role, updated_at = now()
            """);
        command.Parameters.AddWithValue("id", councilId);
        command.Parameters.AddWithValue("lecturers", members.Select(member => member.LecturerId).ToArray());
        command.Parameters.AddWithValue("roles", members.Select(member => member.Role).ToArray());
        await command.ExecuteNonQueryAsync(change.Ct);
    }

    /// <summary>Locks the theses in a fixed order, so two councils never wait for each other.</summary>
    private static async Task<int> CountJoinableAsync(Change change, LockedCouncil council, Guid[] thesisIds)
    {
        await using (var rows = change.CreateCommand("SELECT id FROM theses WHERE id=ANY(@theses) OR council_id=@council ORDER BY id FOR UPDATE"))
        {
            rows.Parameters.AddWithValue("theses", thesisIds);
            rows.Parameters.AddWithValue("council", council.Id);
            await rows.ExecuteNonQueryAsync(change.Ct);
        }
        await using var command = change.CreateCommand($"SELECT count(*)::int FROM theses t WHERE t.id=ANY(@theses) AND {CouncilReader.CanJoin}");
        command.Parameters.AddWithValue("theses", thesisIds);
        command.Parameters.AddWithValue("department", council.DepartmentId);
        command.Parameters.AddWithValue("semester", council.SemesterId);
        command.Parameters.AddWithValue("council", council.Id);
        return (int)(await command.ExecuteScalarAsync(change.Ct))!;
    }

    private static async Task<Refusal?> CheckReadyAsync(Change change, Guid councilId)
    {
        await using var command = change.CreateCommand($"""
            SELECT EXISTS (SELECT 1 FROM thesis_council_members WHERE council_id=@id AND role='{CouncilRole.Secretary}'),
                EXISTS (SELECT 1 FROM theses WHERE council_id=@id),
                (SELECT string_agg(s.student_code,', ' ORDER BY s.student_code) FROM theses t JOIN students s ON s.id=t.student_id
                    WHERE t.council_id=@id AND t.status<>'{ThesisStatus.InProgress}'),
                (SELECT string_agg(s.student_code,', ' ORDER BY s.student_code) FROM theses t JOIN students s ON s.id=t.student_id
                    WHERE t.council_id=@id AND t.reviewer_id IS NULL),
                (SELECT string_agg(s.student_code,', ' ORDER BY s.student_code) FROM theses t JOIN students s ON s.id=t.student_id
                    JOIN thesis_council_members m ON m.council_id=t.council_id AND m.lecturer_id=t.supervisor_id
                    WHERE t.council_id=@id AND m.role='{CouncilRole.Secretary}'),
                EXISTS (SELECT 1 FROM thesis_council_members WHERE council_id=@id AND role='{CouncilRole.Chair}'),
                (SELECT defends_at IS NOT NULL AND room IS NOT NULL FROM thesis_councils WHERE id=@id)
            """);
        command.Parameters.AddWithValue("id", councilId);
        return (await Sql.ReadAllAsync(command, reader =>
            !reader.GetBoolean(0) ? new Refusal(409, "Hội đồng cần có thư ký để nhập điểm.")
            : !reader.GetBoolean(1) ? new Refusal(409, "Hội đồng chưa có khóa luận nào.")
            : Sql.ReadText(reader, 2) is { } closed ? new Refusal(409, $"Hội đồng có khóa luận đã kết thúc của sinh viên {closed}.")
            : Sql.ReadText(reader, 3) is { } unread ? new Refusal(409, $"Chưa chọn giảng viên phản biện cho sinh viên {unread}.")
            : Sql.ReadText(reader, 4) is { } supervised ? new Refusal(409, $"{ThesisRules.SupervisorIsSecretary} Sinh viên: {supervised}.")
            : !reader.GetBoolean(5) ? new Refusal(409, "Hội đồng cần có chủ tịch.")
            : !reader.GetBoolean(6) ? new Refusal(409, "Hội đồng cần có thời gian và phòng bảo vệ.")
            : null, change.Ct)).Single();
    }

    private static async Task<Refusal?> CheckUnscoredAsync(Change change, Guid councilId)
    {
        await using var command = change.CreateCommand($"SELECT EXISTS (SELECT 1 FROM theses t WHERE t.council_id=@id AND {ThesesSql.HasScores})");
        command.Parameters.AddWithValue("id", councilId);
        return (bool)(await command.ExecuteScalarAsync(change.Ct))! ? new(409, "Hội đồng đã nhập điểm nên không mở lại được.") : null;
    }

    private static async Task<CouncilContent> ReadContentAsync(Change change, Guid councilId)
    {
        var members = await CouncilReader.ReadMembersAsync(change.Connection, councilId, change.Ct);
        await using var command = change.CreateCommand("""
            SELECT name,defends_at,room,ARRAY(SELECT id FROM theses WHERE council_id=c.id ORDER BY id) FROM thesis_councils c WHERE id=@id
            """);
        command.Parameters.AddWithValue("id", councilId);
        return (await Sql.ReadAllAsync(command, reader => new CouncilContent(reader.GetString(0),
            Sql.ReadValue<DateTimeOffset>(reader, 1), Sql.ReadText(reader, 2),
            [.. members.Select(member => new MemberContent(member.Id, member.Role))], reader.GetFieldValue<Guid[]>(3)), change.Ct)).Single();
    }

    private static void AddContent(NpgsqlCommand command, CouncilContent content)
    {
        command.Parameters.AddWithValue("name", content.Name);
        command.Parameters.AddWithValue("defends_at", NpgsqlTypes.NpgsqlDbType.TimestampTz,
            (object?)content.DefendsAt?.ToUniversalTime() ?? DBNull.Value);
        Sql.AddText(command, "room", content.Room);
    }
}
