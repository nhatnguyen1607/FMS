using System.Data;
using Fms.EOffice.Models;
using Fms.Files.Interfaces;
using Fms.Shared.Http;
using Fms.Shared.Infrastructure;
using Fms.Teaching.Interfaces;
using Npgsql;

namespace Fms.EOffice.Data;

internal sealed class RequestReader(NpgsqlDataSource database, IFileStore files, ILecturerTimetable timetable, ClassChangeClashes clashes)
{
    internal async Task<object?> FindAsync(Guid id, RequestScope scope, CancellationToken ct)
    {
        await using var connection = await database.OpenConnectionAsync(ct);
        await using var transaction = await connection.BeginTransactionAsync(IsolationLevel.RepeatableRead, ct);
        var delegation = await DelegationSql.FindAsync(connection, transaction, scope, ct);
        var record = await RequestSql.FindAsync(connection, transaction, id, scope, delegation is not null, ct);
        if (record is null) return null;
        var item = record.Item;
        var steps = await ReadStepsAsync(connection, transaction, id, ct);
        var classChange = await ClassChanges.FindAsync(connection, transaction, id, ct);
        var classCheck = classChange is null ? null : await CheckClassAsync(connection, transaction, item, classChange, ct);
        return new
        {
            item.Id, item.Code, item.Kind, item.Status, item.Title, item.Author, item.Faculty, item.Department, item.StartsOn,
            item.EndsOn, item.Amount, item.StudentName, item.CreatedAt, item.Current, record.Content.Content, record.Student,
            classChange, classCheck, record.FileName, record.Version, steps, actions = RequestRules.Actions(record.Facts, scope),
        };
    }

    /// <summary>The name of the class, and what its new time meets while the request can still go on.</summary>
    private async Task<object> CheckClassAsync(NpgsqlConnection connection, NpgsqlTransaction transaction, RequestItem item, ClassChange move,
        CancellationToken ct)
    {
        var report = item.Status is RequestStatus.Draft or RequestStatus.Pending
            ? await clashes.FindAsync(connection, transaction, item.Id, move, ct) : ClashReport.None;
        var courseName = (await timetable.FindClassAsync(connection, transaction, move.ClassCode, move.SemesterId, ct))?.CourseName;
        return new { courseName, report.Certain, report.Waiting };
    }

    private static async Task<List<RequestStep>> ReadStepsAsync(NpgsqlConnection connection, NpgsqlTransaction transaction,
        Guid id, CancellationToken ct)
    {
        await using var command = new NpgsqlCommand($"""
            SELECT s.step_no,s.approver_role,s.received_at,s.decided_at,u.full_name,s.result,s.reason,
                (r.status='PENDING' AND s.decided_at IS NULL AND {RequestSql.Overdue}),
                s.approver_role='Dean' AND s.decided_at IS NOT NULL AND EXISTS (SELECT 1 FROM delegations d
                    WHERE d.faculty_id=r.faculty_id AND d.vice_dean_id=s.decided_by AND d.created_at <= s.decided_at
                        AND coalesce(d.ended_at >= s.decided_at,true)
                        AND (s.decided_at AT TIME ZONE {VietnamDate.Zone})::date BETWEEN d.starts_on AND d.ends_on)
            FROM request_steps s JOIN requests r ON r.id=s.request_id LEFT JOIN users u ON u.id=s.decided_by
            WHERE s.request_id=@id ORDER BY s.step_no
            """, connection, transaction);
        command.Parameters.AddWithValue("id", id);
        return await Sql.ReadAllAsync(command, row => new RequestStep(row.GetInt16(0), row.GetString(1), Sql.ReadValue<DateTime>(row, 2),
            Sql.ReadValue<DateTime>(row, 3), Sql.ReadText(row, 4), row.GetBoolean(8), Sql.ReadText(row, 5), Sql.ReadText(row, 6),
            row.GetBoolean(7)), ct);
    }

    internal async Task<StoredFile?> OpenFileAsync(Guid id, RequestScope scope, CancellationToken ct)
    {
        await using var connection = await database.OpenConnectionAsync(ct);
        await using var transaction = await connection.BeginTransactionAsync(IsolationLevel.RepeatableRead, ct);
        var delegation = await DelegationSql.FindAsync(connection, transaction, scope, ct);
        var record = await RequestSql.FindAsync(connection, transaction, id, scope, delegation is not null, ct);
        if (record?.FileId is not { } fileId || await files.OpenAsync(fileId, ct) is not { } file) return null;
        // Admin IT reads the history, and what a draft holds is only for its author.
        return record.Item.Status == RequestStatus.Draft ? file with { Id = null } : file;
    }

    internal async Task<object?> DepartmentsAsync(RequestScope scope, CancellationToken ct)
    {
        if (scope.Role == "Lecturer") return null;
        await using var connection = await database.OpenConnectionAsync(ct);
        await using var transaction = await connection.BeginTransactionAsync(IsolationLevel.RepeatableRead, ct);
        if (scope.Role == "ViceDean" && await DelegationSql.FindAsync(connection, transaction, scope, ct) is null) return null;
        return await DepartmentOption.ReadAllAsync(connection, scope.Faculty, scope.Department, ct);
    }

    internal async Task<List<Student>> StudentsAsync(Guid faculty, string? search, CancellationToken ct)
    {
        await using var command = database.CreateCommand($"""
            SELECT id,student_code,full_name FROM students
            WHERE faculty_id=@faculty AND {StudentSql.Studying} AND (@search IS NULL OR student_code ILIKE @search OR full_name ILIKE @search)
            ORDER BY full_name,student_code LIMIT 20
            """);
        command.Parameters.AddWithValue("faculty", faculty);
        Sql.AddSearch(command, search);
        return await Sql.ReadAllAsync(command, row => new Student(row.GetGuid(0), row.GetString(1), row.GetString(2)), ct);
    }

    internal async Task<(object? Options, Refusal? Refusal)> ClassOptionsAsync(Guid semesterId, Guid? requestId, RequestScope scope,
        CancellationToken ct)
    {
        if (requestId is null && !scope.CanWriteClasses) return (null, Refusal.NotAllowed);
        await using var connection = await database.OpenConnectionAsync(ct);
        await using var transaction = await connection.BeginTransactionAsync(IsolationLevel.RepeatableRead, ct);
        var lecturer = scope.Person;
        if (requestId is { } id)
        {
            var delegation = await DelegationSql.FindAsync(connection, transaction, scope, ct);
            var record = await RequestSql.FindAsync(connection, transaction, id, scope, delegation is not null, ct);
            if (record is null) return (null, RequestRules.Missing);
            if (RequestRules.Edit.Check(record.Facts, scope) is { } refusal) return (null, refusal);
            if (record.Item.Kind != RequestKind.ClassChange) return (null, new(400, "Hãy chọn đơn đổi lịch giảng."));
            lecturer = record.Facts.Author;
        }

        await using var command = new NpgsqlCommand(RequestSql.SemesterById, connection, transaction);
        var semester = await RequestSql.ReadSemesterAsync(command, semesterId, ct);
        if (semester is null) return (null, new(400, "Hãy chọn một học kỳ."));
        return (new { semester.StartsOn, semester.EndsOn, classes = await timetable.ReadAsync(connection, transaction, lecturer, semesterId, ct) }, null);
    }
}
