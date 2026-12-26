using Fms.EOffice.Models;
using Fms.Shared.Infrastructure;
using Npgsql;

namespace Fms.EOffice.Data;

internal static class RequestSql
{
    internal const string Overdue = $"coalesce(s.received_at < {ReviewSql.Cutoff},false)";
    internal const string Current = """
        LEFT JOIN request_steps s ON r.status='PENDING' AND s.request_id=r.id AND s.received_at IS NOT NULL AND s.decided_at IS NULL
        """;
    internal const string Lookups = """
        JOIN users author ON author.id=r.created_by
        JOIN faculties faculty ON faculty.id=r.faculty_id
        LEFT JOIN departments department ON department.id=r.department_id
        LEFT JOIN students student ON student.id=r.student_id
        """;
    internal const string Item = $"""
        r.id,r.code,r.kind,r.status,r.title,r.created_by,author.full_name,r.faculty_id,faculty.name,
        r.department_id,department.name,r.starts_on,r.ends_on,r.amount,student.full_name,r.created_at,
        s.step_no,s.approver_role,s.received_at,{Overdue},{RequestRules.MayDecide},r.cancel_requested_at
        """;

    internal static RequestItem ReadItem(NpgsqlDataReader row)
    {
        var department = Sql.ReadValue<Guid>(row, 9);
        return new(row.GetGuid(0), row.GetString(1), row.GetString(2), row.GetString(3), row.GetString(4),
            new(row.GetGuid(5), row.GetString(6)), new(row.GetGuid(7), row.GetString(8)),
            department is null ? null : new(department.Value, row.GetString(10)), Sql.ReadValue<DateOnly>(row, 11),
            Sql.ReadValue<DateOnly>(row, 12), Sql.ReadValue<long>(row, 13), Sql.ReadText(row, 14), row.GetDateTime(15),
            row.IsDBNull(16) ? null : new(row.GetInt16(16), row.GetString(17), row.GetDateTime(18), row.GetBoolean(19), row.GetBoolean(20)),
            Sql.ReadValue<DateTime>(row, 21));
    }

    internal static async Task<RequestRecord?> FindAsync(NpgsqlConnection connection, NpgsqlTransaction transaction,
        Guid id, RequestScope scope, bool delegated, CancellationToken ct)
    {
        await using var command = new NpgsqlCommand($"""
            SELECT {Item},r.content,r.student_id,student.student_code,r.file_id,f.file_name,r.updated_at,
                EXISTS (SELECT 1 FROM request_steps WHERE request_id=r.id AND decided_at IS NOT NULL),
                r.cancel_reason,coalesce(r.ends_on<{VietnamDate.Today},false) OR EXISTS (SELECT 1 FROM class_changes c
                    WHERE c.request_id=r.id AND least(c.old_date,c.new_date)<{VietnamDate.Today})
            FROM requests r {Lookups} {Current}
            LEFT JOIN files f ON f.id=r.file_id
            WHERE r.id=@id AND ({RequestScope.Visible})
            """, connection, transaction);
        command.Parameters.AddWithValue("id", id);
        scope.Add(command, delegated);
        return (await Sql.ReadAllAsync(command, row =>
        {
            var item = ReadItem(row);
            var studentId = Sql.ReadValue<Guid>(row, 23);
            return new RequestRecord(item, new(id, item.Kind, item.Status, item.Author.Id, item.Faculty.Id, item.Department?.Id,
                row.GetBoolean(28), item.Current, item.CancelRequestedAt is not null, row.GetBoolean(30)), row.GetFieldValue<DateTimeOffset>(27),
                new(item.Title, row.GetString(22), item.StartsOn, item.EndsOn, item.Amount, studentId),
                studentId is null ? null : new(studentId.Value, row.GetString(24), item.StudentName!),
                Sql.ReadValue<Guid>(row, 25), Sql.ReadText(row, 26), Sql.ReadText(row, 29));
        }, ct)).SingleOrDefault();
    }

    internal static async Task<Semester?> ReadSemesterAsync(NpgsqlCommand command, Guid semesterId, CancellationToken ct)
    {
        command.Parameters.AddWithValue("id", semesterId);
        return (await Sql.ReadAllAsync(command, row => new Semester(row.GetString(0), row.GetFieldValue<DateOnly>(1),
            row.GetFieldValue<DateOnly>(2)), ct)).SingleOrDefault();
    }

    internal const string SemesterById = "SELECT code,starts_on,ends_on FROM semesters WHERE id=@id";
}
