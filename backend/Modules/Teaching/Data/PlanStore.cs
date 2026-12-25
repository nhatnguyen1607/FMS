using Fms.Lecturers.Interfaces;
using Fms.Shared.Interfaces;
using Fms.Teaching.Models;
using Npgsql;
using NpgsqlTypes;

namespace Fms.Teaching.Data;

/// <summary>Opens plans and moves them from one status to the next. Callers check the role first.</summary>
internal sealed class PlanStore(NpgsqlDataSource database, HoursKeeper hours, SectionUpdater sections, IClosedYears closedYears,
    IAuditLog audit, INotificationSender notifications)
{
    /// <summary>Creates a draft with the received sections for every department of the faculty that has none, and tells their heads.</summary>
    internal async Task<(int Opened, Refusal? Refusal)> OpenAsync(Guid semesterId, PlanScope scope, Actor actor, CancellationToken ct)
    {
        await using var connection = await database.OpenConnectionAsync(ct);
        await using var transaction = await connection.BeginTransactionAsync(ct);
        if (await FindAcademicYearAsync(connection, semesterId, ct) is not { } year) return (0, new(400, "Hãy chọn một học kỳ có trong danh sách."));
        if (await closedYears.IsClosedAsync(connection, transaction, year, scope.FacultyId, [], ct)) return (0, Refusal.ClosedYear);

        if (!await HasReceivedSectionsAsync(connection, semesterId, scope, ct))
            return (0, new(409, "Chưa nhận được dữ liệu lớp học phần của học kỳ này từ Phòng Đào tạo."));

        var opened = await AddDraftsAsync(connection, transaction, semesterId, scope, ct);
        if (opened.Count == 0) return (0, new(409, "Mọi Bộ môn trong Khoa đã có bản phân công của học kỳ này."));
        foreach (var (planId, departmentId) in opened)
        {
            await audit.RecordAsync(connection, transaction, new(actor, "teaching_plan.opened", "teaching_plans", planId, null,
                new { semesterId, departmentId, status = PlanStatus.Draft }), ct);
            var plan = await PlanLock.ByPlanAsync(connection, transaction, planId, scope, ct);
            await sections.UpdateAsync(connection, transaction, plan!, actor, ct);
            await NotifyAsync(connection, transaction, "teaching_plan.opened", planId, HeadsOfDepartment, departmentId, ct);
        }
        await transaction.CommitAsync(ct);
        return (opened.Count, null);
    }

    internal Task<Refusal?> SubmitAsync(Guid planId, PlanScope scope, Actor actor, CancellationToken ct) =>
        MoveAsync(planId, scope, new(PlanStatus.CanBeEdited, PlanStatus.Proposed, "teaching_plan.submitted", null, Reviewed: false), actor, ct,
            CheckReadyAsync);

    internal Task<Refusal?> ApproveAsync(Guid planId, PlanScope scope, Actor actor, CancellationToken ct) =>
        MoveAsync(planId, scope, new(status => status == PlanStatus.Proposed, PlanStatus.Approved, "teaching_plan.approved", null), actor, ct,
            CheckUnchangedAsync);

    internal Task<Refusal?> RejectAsync(Guid planId, string reason, PlanScope scope, Actor actor, CancellationToken ct) =>
        MoveAsync(planId, scope, new(status => status == PlanStatus.Proposed, PlanStatus.Rejected, "teaching_plan.rejected", reason), actor, ct);

    internal Task<Refusal?> ReopenAsync(Guid planId, string reason, PlanScope scope, Actor actor, CancellationToken ct) =>
        MoveAsync(planId, scope, new(status => status == PlanStatus.Approved, PlanStatus.Draft, "teaching_plan.reopened", reason), actor, ct);

    private const string HeadsOfDepartment = "role='DepartmentHead' AND department_id=@place";
    private const string DeansOfFaculty = "role='Dean' AND faculty_id=@place";

    private sealed record Move(Func<string, bool> From, string To, string Action, string? Note, bool Reviewed = true);

    private async Task<Refusal?> MoveAsync(Guid planId, PlanScope scope, Move move, Actor actor, CancellationToken ct,
        Func<NpgsqlConnection, NpgsqlTransaction, PlanLock, CancellationToken, Task<Refusal?>>? check = null)
    {
        await using var connection = await database.OpenConnectionAsync(ct);
        await using var transaction = await connection.BeginTransactionAsync(ct);
        if (await PlanLock.ByPlanAsync(connection, transaction, planId, scope, ct) is not { } plan) return Refusal.MissingPlan;
        if (!move.From(plan.Status))
            return new(409, "Bản phân công vừa chuyển sang trạng thái khác. Hãy tải lại trang trước khi thao tác tiếp.");
        if (await closedYears.IsClosedAsync(connection, transaction, plan.AcademicYear, plan.FacultyId, await ReadLecturersAsync(connection, planId, ct), ct))
            return Refusal.ClosedYear;
        if (check is not null && await check(connection, transaction, plan, ct) is { } refusal) return refusal;

        await SaveStatusAsync(connection, transaction, planId, move, actor, ct);
        if (PlanStatus.CanBeEdited(move.To)) await sections.UpdateAsync(connection, transaction, plan, actor, ct);
        await audit.RecordAsync(connection, transaction, new(actor, move.Action, "teaching_plans", planId,
            new { status = plan.Status }, new { status = move.To, note = move.Note }), ct);
        await (move.Reviewed
            ? NotifyAsync(connection, transaction, move.Action, planId, HeadsOfDepartment, plan.DepartmentId, ct)
            : NotifyAsync(connection, transaction, move.Action, planId, DeansOfFaculty, plan.FacultyId, ct));
        await transaction.CommitAsync(ct);
        return null;
    }

    private async Task<Refusal?> CheckReadyAsync(NpgsqlConnection connection, NpgsqlTransaction transaction, PlanLock plan,
        CancellationToken ct)
    {
        await hours.RefreshAsync(connection, transaction, plan, ct);
        var assigned = await ReadAssignedAsync(connection, plan.Id, ct);
        if (assigned.Count == 0) return new(409, "Bản phân công chưa có lớp nào nên chưa thể gửi.");

        var removed = (await SchoolChanges.FindAsync(connection, plan.Id, ct)).Select(change => change.ClassCode).ToList();
        if (removed.Count > 0)
            return new(409, $"Phòng Đào tạo đã bỏ {removed.Count} lớp còn giảng viên: {ListSome(removed)}. Hãy bỏ giảng viên khỏi các lớp này.");

        var clashes = await TeachingSql.FindClashesAsync(connection, [plan.Id], ct);
        var clashing = assigned.Where(section => clashes.ContainsKey(section.Id)).Select(section => section.ClassCode).ToList();
        if (clashing.Count > 0) return new(409, $"Giảng viên đang trùng lịch ở {clashing.Count} lớp: {ListSome(clashing)}.");

        var unassigned = assigned.Where(section => section.LecturerId is null).Select(section => section.ClassCode).ToList();
        if (unassigned.Count > 0)
            return new(409, $"Còn {unassigned.Count} lớp chưa có giảng viên: {ListSome(unassigned)}.");

        var lecturers = assigned.ToLookup(section => section.LecturerId!.Value);
        var loads = await hours.ReadLoadsAsync(connection, [.. lecturers.Select(lecturer => lecturer.Key)], plan.AcademicYear, ct);
        var unexplained = lecturers.Where(lecturer => loads[lecturer.Key].Overloaded && lecturer.All(section => section.Reason is null))
            .Select(lecturer => lecturer.First().LecturerName!).ToList();
        return unexplained.Count > 0
            ? new(409, $"Cần giải trình giảng viên vượt 150% định mức trước khi gửi: {ListSome(unexplained)}.")
            : null;
    }

    private static async Task<Refusal?> CheckUnchangedAsync(NpgsqlConnection connection, NpgsqlTransaction transaction, PlanLock plan,
        CancellationToken ct)
    {
        var changed = (await SchoolChanges.FindAsync(connection, plan.Id, ct)).Select(change => change.ClassCode).ToList();
        return changed.Count > 0
            ? new(409, $"Phòng Đào tạo đã đổi dữ liệu của {changed.Count} lớp sau khi gửi: {ListSome(changed)}. " +
                "Hãy từ chối để Bộ môn xem lại theo dữ liệu mới.")
            : null;
    }

    private static string ListSome(List<string> names) =>
        string.Join(", ", names.Take(5)) + (names.Count > 5 ? ", …" : "");

    private static async Task<List<(Guid Id, string ClassCode, Guid? LecturerId, string? LecturerName, string? Reason)>> ReadAssignedAsync(
        NpgsqlConnection connection, Guid planId, CancellationToken ct)
    {
        await using var command = new NpgsqlCommand("""
            SELECT s.id,s.class_code,u.id,u.full_name,a.overload_reason FROM course_sections s
            LEFT JOIN teaching_assignments a ON a.section_id=s.id AND a.teaching_role='MAIN' LEFT JOIN users u ON u.id=a.lecturer_id
            WHERE s.plan_id=@plan ORDER BY s.class_code
            """, connection);
        command.Parameters.AddWithValue("plan", planId);
        await using var reader = await command.ExecuteReaderAsync(ct);
        var sections = new List<(Guid, string, Guid?, string?, string?)>();
        while (await reader.ReadAsync(ct))
            sections.Add((reader.GetGuid(0), reader.GetString(1), TeachingSql.ReadId(reader, 2), TeachingSql.ReadText(reader, 3),
                TeachingSql.ReadText(reader, 4)));
        return sections;
    }

    private static async Task SaveStatusAsync(NpgsqlConnection connection, NpgsqlTransaction transaction, Guid planId, Move move,
        Actor actor, CancellationToken ct)
    {
        await using var command = new NpgsqlCommand("""
            UPDATE teaching_plans SET status=@status, reviewed_by=@reviewer,
                reviewed_at=CASE WHEN @reviewer IS NULL THEN NULL ELSE now() END, review_note=@note, updated_at = now()
            WHERE id=@id
            """, connection, transaction);
        command.Parameters.AddWithValue("id", planId);
        command.Parameters.AddWithValue("status", move.To);
        TeachingSql.AddId(command, "reviewer", move.Reviewed ? actor.UserId : null);
        command.Parameters.AddWithValue("note", NpgsqlDbType.Text, (object?)move.Note ?? DBNull.Value);
        await command.ExecuteNonQueryAsync(ct);
    }

    private static async Task<short?> FindAcademicYearAsync(NpgsqlConnection connection, Guid semesterId, CancellationToken ct)
    {
        await using var command = new NpgsqlCommand("SELECT academic_year FROM semesters WHERE id=@id", connection);
        command.Parameters.AddWithValue("id", semesterId);
        return await command.ExecuteScalarAsync(ct) as short?;
    }

    private static async Task<List<Guid>> ReadLecturersAsync(NpgsqlConnection connection, Guid planId, CancellationToken ct)
    {
        await using var command = new NpgsqlCommand("""
            SELECT DISTINCT a.lecturer_id FROM teaching_assignments a JOIN course_sections s ON s.id=a.section_id WHERE s.plan_id=@plan
            """, connection);
        command.Parameters.AddWithValue("plan", planId);
        await using var reader = await command.ExecuteReaderAsync(ct);
        var lecturers = new List<Guid>();
        while (await reader.ReadAsync(ct)) lecturers.Add(reader.GetGuid(0));
        return lecturers;
    }

    private static async Task<bool> HasReceivedSectionsAsync(NpgsqlConnection connection, Guid semesterId, PlanScope scope,
        CancellationToken ct)
    {
        await using var command = new NpgsqlCommand($"""
            SELECT EXISTS (SELECT 1 FROM received_sections r JOIN courses c ON c.id=r.course_id JOIN departments d ON d.id=c.department_id
                WHERE r.semester_id=@semester AND {TeachingSql.PlanInScope})
            """, connection);
        command.Parameters.AddWithValue("semester", semesterId);
        TeachingSql.AddScope(command, scope);
        return (bool)(await command.ExecuteScalarAsync(ct))!;
    }

    private static async Task<List<(Guid PlanId, Guid DepartmentId)>> AddDraftsAsync(NpgsqlConnection connection,
        NpgsqlTransaction transaction, Guid semesterId, PlanScope scope, CancellationToken ct)
    {
        await using var command = new NpgsqlCommand($"""
            INSERT INTO teaching_plans (department_id, semester_id)
            SELECT d.id,@semester FROM departments d WHERE {TeachingSql.PlanInScope} ORDER BY d.id
            ON CONFLICT (department_id, semester_id) DO NOTHING RETURNING id,department_id
            """, connection, transaction);
        command.Parameters.AddWithValue("semester", semesterId);
        TeachingSql.AddScope(command, scope);
        await using var reader = await command.ExecuteReaderAsync(ct);
        var plans = new List<(Guid, Guid)>();
        while (await reader.ReadAsync(ct)) plans.Add((reader.GetGuid(0), reader.GetGuid(1)));
        return plans;
    }

    private async Task NotifyAsync(NpgsqlConnection connection, NpgsqlTransaction transaction, string kind, Guid planId,
        string recipients, Guid placeId, CancellationToken ct)
    {
        var people = new List<Guid>();
        await using (var command = new NpgsqlCommand($"SELECT DISTINCT user_id FROM assignments WHERE {recipients}", connection, transaction))
        {
            command.Parameters.AddWithValue("place", placeId);
            await using var reader = await command.ExecuteReaderAsync(ct);
            while (await reader.ReadAsync(ct)) people.Add(reader.GetGuid(0));
        }
        await notifications.SendAsync(connection, transaction, new(people, kind, "teaching_plans", planId), ct);
    }
}
