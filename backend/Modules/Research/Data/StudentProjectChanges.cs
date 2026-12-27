using Fms.Files.Interfaces;
using Fms.Research.Models;
using Fms.Shared.Http;
using Fms.Shared.Infrastructure;
using Npgsql;

namespace Fms.Research.Data;

internal sealed record StudentMember(Guid StudentId, bool IsLeader);
internal sealed record StudentProjectInput(short AcademicYear, string? Title, DateOnly DueOn, StudentMember?[]? Members, DateTimeOffset? Version);

internal sealed class StudentProjectChanges(ProposalChanges changes)
{
    internal const string History = """
        'title',p.title,'academicYear',p.academic_year,'dueOn',p.due_on,
        'members',(SELECT jsonb_agg(s.full_name || ' (' || s.student_code || ')' ORDER BY m.is_leader DESC,s.student_code)
            FROM student_project_members m JOIN students s ON s.id=m.student_id WHERE m.project_id=p.id),
        'leader',(SELECT s.full_name || ' (' || s.student_code || ')' FROM student_project_members m
            JOIN students s ON s.id=m.student_id WHERE m.project_id=p.id AND m.is_leader),
        'reportFile',(SELECT file_name FROM files WHERE id=p.report_file_id),
        'fileId',p.minutes_file_id
        """;

    internal Task<ProposalSave> SaveAsync(ProposalRequest request, Guid? id, StudentProjectInput input) =>
        changes.RunAsync(request, ProposalSql.Projects, id, ProposalAction.Edit, new(input.Version), null, async (change, today, _) =>
        {
            var title = WorkText.ReadTitle(input.Title);
            if (!InputText.HasLength(title, 2, 300)) return ProposalSave.Deny(new(400, "Tên đề tài cần từ 2 đến 300 ký tự."));
            if (input.DueOn < today) return ProposalSave.Deny(new(400, "Hạn nghiệm thu phải từ hôm nay trở đi."));
            if (input.Members is not { Length: >= 1 and <= 20 } || input.Members.Contains(null))
                return ProposalSave.Deny(new(400, "Nhóm cần từ 1 đến 20 sinh viên."));
            var students = input.Members.Select(member => member!.StudentId).ToArray();
            if (students.Distinct().Count() != students.Length)
                return ProposalSave.Deny(new(400, "Mỗi sinh viên chỉ có một lần trong nhóm."));
            if (input.Members.Count(member => member!.IsLeader) != 1)
                return ProposalSave.Deny(new(400, "Nhóm cần đúng một trưởng nhóm."));
            var leader = input.Members.Single(member => member!.IsLeader)!.StudentId;
            var faculty = request.Scope.FacultyId!.Value;
            if (await CheckAsync(change, id, faculty, input.AcademicYear, students) is { } problem)
                return ProposalSave.Deny(problem);
            await using var command = change.CreateCommand(id is null ? """
                INSERT INTO student_projects (faculty_id,academic_year,title,due_on,supervisor_id)
                VALUES (@faculty,@year,@title,@due,@me) RETURNING id
                """ : """
                UPDATE student_projects SET academic_year=@year,title=@title,due_on=@due,return_reason=NULL,updated_at=clock_timestamp()
                WHERE id=@id RETURNING id
                """);
            Sql.AddId(command, "id", id);
            command.Parameters.AddWithValue("faculty", faculty);
            command.Parameters.AddWithValue("year", input.AcademicYear);
            command.Parameters.AddWithValue("title", title);
            command.Parameters.AddWithValue("due", input.DueOn);
            command.Parameters.AddWithValue("me", change.ActorId);
            var project = (Guid)(await command.ExecuteScalarAsync(change.Ct))!;
            await using var members = change.CreateCommand("""
                DELETE FROM student_project_members WHERE project_id=@project;
                INSERT INTO student_project_members (project_id,student_id,is_leader)
                SELECT @project,student,student=@leader FROM unnest(@students) student
                """);
            members.Parameters.AddWithValue("project", project);
            members.Parameters.AddWithValue("students", students);
            members.Parameters.AddWithValue("leader", leader);
            await members.ExecuteNonQueryAsync(change.Ct);
            return new(project, null);
        });

    private static async Task<Refusal?> CheckAsync(Change change, Guid? id, Guid faculty, short year, Guid[] students)
    {
        await using var term = change.CreateCommand("SELECT 1 FROM semesters WHERE academic_year=@year LIMIT 1");
        term.Parameters.AddWithValue("year", year);
        if (await term.ExecuteScalarAsync(change.Ct) is null) return new(400, "Năm học này chưa có trong dữ liệu của Phòng Đào tạo.");
        await using var command = change.CreateCommand($"""
            SELECT full_name,student_code,({StudentSql.Studying} AND faculty_id=coalesce((SELECT faculty_id FROM student_projects WHERE id=@id),@faculty)) OR EXISTS (
                SELECT 1 FROM student_project_members WHERE project_id=@id AND student_id=s.id)
            FROM students s WHERE id=ANY(@students) ORDER BY id FOR SHARE
            """);
        Sql.AddId(command, "id", id);
        command.Parameters.AddWithValue("faculty", faculty);
        command.Parameters.AddWithValue("students", students);
        var rows = await Sql.ReadAllAsync(command, row => (Name: $"{row.GetString(0)} ({row.GetString(1)})", Valid: row.GetBoolean(2)), change.Ct);
        foreach (var row in rows)
            if (!row.Valid) return new(409, $"{row.Name} không còn học hoặc không thuộc Khoa.");
        return rows.Count == students.Length ? null : new(409, "Không tìm thấy sinh viên trong nhóm.");
    }

    internal async Task<ProposalSave> UploadAsync(ProposalRequest request, Guid id, ProposalAction action, UploadedFile file,
        VersionCheck version, string? result)
    {
        if (action == ProposalAction.Result && result is not ("PASSED" or "FAILED"))
            return ProposalSave.Deny(new(400, "Hãy chọn kết quả nghiệm thu."));
        return await changes.RunAsync(request, ProposalSql.Projects, id, action, version, file, async (change, _, fileId) =>
        {
            await using var command = change.CreateCommand(action == ProposalAction.Report
                ? "UPDATE student_projects SET report_file_id=@file,status='SUBMITTED',updated_at=clock_timestamp() WHERE id=@id"
                : "UPDATE student_projects SET minutes_file_id=@file,result=@result,status='FINISHED',updated_at=clock_timestamp() WHERE id=@id");
            command.Parameters.AddWithValue("id", id);
            command.Parameters.AddWithValue("file", fileId!.Value);
            Sql.AddText(command, "result", result);
            await command.ExecuteNonQueryAsync(change.Ct);
            return new(id, null);
        });
    }

    /// <summary>Changes the result, the minutes or both. The history keeps the way to the old minutes.</summary>
    internal async Task<ProposalSave> CorrectAsync(ProposalRequest request, Guid id, UploadedFile? minutes, ReasonInput input, string? result)
    {
        if (result is not ("PASSED" or "FAILED")) return ProposalSave.Deny(new(400, "Hãy chọn kết quả nghiệm thu."));
        if (!input.TryRead(out var reason)) return ProposalSave.Deny(new(400, ReasonInput.Problem));
        return await changes.RunAsync(request, ProposalSql.Projects, id, ProposalAction.Correction, new(input.Version), minutes, async (change, _, fileId) =>
        {
            await using var command = change.CreateCommand("""
                UPDATE student_projects SET result=@result,minutes_file_id=coalesce(@file,minutes_file_id),updated_at=clock_timestamp()
                WHERE id=@id AND (result<>@result OR @file IS NOT NULL)
                """);
            command.Parameters.AddWithValue("id", id);
            command.Parameters.AddWithValue("result", result);
            Sql.AddId(command, "file", fileId);
            return await command.ExecuteNonQueryAsync(change.Ct) == 0
                ? ProposalSave.Deny(new(400, "Hãy đổi kết quả hoặc chọn biên bản mới.")) : new(id, null, reason);
        });
    }
}
