using Fms.EOffice.Models;
using Fms.Shared.Http;
using Fms.Shared.Infrastructure;
using static Fms.EOffice.Data.RequestChanges;

namespace Fms.EOffice.Data;

/// <summary>Everything that the author wrote.</summary>
internal sealed record WrittenRequest(RequestContent Content, ClassChange? ClassChange, Guid? FileId);

internal static class RequestWorkflow
{
    internal static readonly Refusal DeanWritesNothing = new(403, "Trưởng khoa chưa tạo đơn trên FMS được.");

    internal static async Task<Refusal?> SubmitAsync(Change change, RequestFacts facts, WrittenRequest sent)
    {
        if (await IsDeanAsync(change, facts.Author, facts.Faculty)) return DeanWritesNothing;
        var dean = await RecipientsAsync(change, facts, "Dean", includeDelegates: false);
        var head = facts.Department is { } department &&
            !await AuthorHeadsAsync(change, facts.Author, department);
        if (head && (await RecipientsAsync(change, facts, "DepartmentHead")).Count == 0)
            return new(409, "Bộ môn chưa có Trưởng Bộ môn. Admin IT cần cấp vai trò này trước khi gửi.");
        if (dean.Count == 0)
            return new(409, "Khoa chưa có Trưởng khoa. Admin IT cần cấp vai trò này trước khi gửi.");

        var role = head ? "DepartmentHead" : "Dean";
        await using var command = change.CreateCommand("""
            INSERT INTO request_steps (request_id,step_no,approver_role,received_at)
            SELECT @id,1,@role,clock_timestamp()
            UNION ALL SELECT @id,2,'Dean',NULL WHERE @head
            """);
        command.Parameters.AddWithValue("id", facts.Id);
        command.Parameters.AddWithValue("role", role);
        command.Parameters.AddWithValue("head", head);
        await command.ExecuteNonQueryAsync(change.Ct);
        await SetStatusAsync(change, facts.Id, RequestStatus.Pending);
        await change.RecordAsync("request.submitted", RequestChanges.Table, facts.Id, new { facts.Status },
            new { status = RequestStatus.Pending, stepNo = 1, role, sent.Content, sent.ClassChange, sent.FileId });
        await change.NotifyAsync("request.waiting", RequestChanges.Table, facts.Id, await RecipientsAsync(change, facts, role));
        return null;
    }

    internal static async Task<List<Guid>> RecipientsAsync(Change change, RequestFacts facts, string role, bool includeDelegates = true)
    {
        await using var command = change.CreateCommand($"""
            SELECT DISTINCT u.id FROM assignments a JOIN users u ON u.id=a.user_id
            WHERE u.status='ACTIVE' AND u.id<>@author AND a.faculty_id=@faculty AND (
                (a.role=@role AND (@role='Dean' OR a.department_id=@department))
                OR (@role='Dean' AND @include AND a.role='ViceDean' AND EXISTS (
                    SELECT 1 FROM delegations d WHERE d.faculty_id=a.faculty_id AND d.vice_dean_id=u.id AND {DelegationSql.Valid})))
            ORDER BY u.id
            """);
        command.Parameters.AddWithValue("author", facts.Author);
        command.Parameters.AddWithValue("faculty", facts.Faculty);
        command.Parameters.AddWithValue("role", role);
        Sql.AddId(command, "department", facts.Department);
        command.Parameters.AddWithValue("include", includeDelegates);
        return await Sql.ReadAllAsync(command, row => row.GetGuid(0), change.Ct);
    }

    internal static async Task<bool> IsDeanAsync(Change change, Guid person, Guid faculty)
    {
        await using var command = change.CreateCommand("""
            SELECT EXISTS (SELECT 1 FROM assignments WHERE user_id=@person AND faculty_id=@faculty AND role='Dean')
            """);
        command.Parameters.AddWithValue("person", person);
        command.Parameters.AddWithValue("faculty", faculty);
        return (bool)(await command.ExecuteScalarAsync(change.Ct))!;
    }

    private static async Task<bool> AuthorHeadsAsync(Change change, Guid author, Guid department)
    {
        await using var command = change.CreateCommand("""
            SELECT EXISTS (SELECT 1 FROM assignments WHERE user_id=@author AND department_id=@department AND role='DepartmentHead')
            """);
        command.Parameters.AddWithValue("author", author);
        command.Parameters.AddWithValue("department", department);
        return (bool)(await command.ExecuteScalarAsync(change.Ct))!;
    }
}
