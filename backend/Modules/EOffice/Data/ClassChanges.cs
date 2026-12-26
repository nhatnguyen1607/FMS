using Fms.EOffice.Interfaces;
using Fms.EOffice.Models;
using Fms.Shared.Http;
using Fms.Shared.Infrastructure;
using Fms.Teaching.Interfaces;
using Npgsql;

namespace Fms.EOffice.Data;

internal sealed class ClassChanges(ILecturerTimetable timetable, ClassChangeClashes clashes, IClassDay days)
{
    private const string Columns = """
        c.semester_id,t.code,c.class_code,c.old_date,c.old_first_period,c.old_last_period,
        c.new_date,c.new_first_period,c.new_last_period,c.new_room
        """;

    internal async Task<(ClassChange? Move, Refusal? Refusal)> CheckAsync(Change change, Guid author, Guid? id,
        ProposedClassChange input)
    {
        var classes = await timetable.ReadAsync(change.Connection, change.Transaction, author, input.SemesterId, change.Ct);
        var taught = classes.FirstOrDefault(item => item.ClassCode == input.ClassCode);
        if (taught is null) return (null, new(400, "Hãy chọn một lớp bạn đang dạy."));

        await using var dates = change.CreateCommand(RequestSql.SemesterById);
        var semester = (await RequestSql.ReadSemesterAsync(dates, input.SemesterId, change.Ct))!;
        var session = input.OldDate is { } day && semester.Includes(day)
            ? taught.Sessions.FirstOrDefault(session => session.Weekday == VietnamDate.Weekday(day) && session.FirstPeriod == input.OldFirstPeriod)
            : null;
        if (session is null || session.LastPeriod > 20)
            return (null, new(400, "Ngày học cũ không khớp với thời khóa biểu của lớp."));
        if (input.NewDate is not { } newDate || !semester.Includes(newDate))
            return (null, new(400, "Ngày học mới phải nằm trong học kỳ."));
        if (input.NewFirstPeriod is not { } first || input.NewLastPeriod is not { } last || last < first)
            return (null, new(400, "Tiết học mới phải từ 1 đến 20 và theo đúng thứ tự."));
        if (!InputText.HasLength(input.NewRoom, 1, 50))
            return (null, new(400, "Phòng học mới cần từ 1 đến 50 ký tự."));

        var move = new ClassChange(input.SemesterId, semester.Code, taught.ClassCode, input.OldDate!.Value, (short)session.FirstPeriod,
            (short)session.LastPeriod, newDate, first, last, input.NewRoom);
        if (move.OldDate == newDate && move.OldFirstPeriod == first && move.OldLastPeriod == last && RoomCode.IsSame(session.Room, move.NewRoom))
            return (null, new(400, "Lịch mới phải khác lịch cũ."));

        await change.LockTextAsync($"request-session:{move.SemesterId}:{move.ClassCode}:{move.OldDate:O}:{move.OldFirstPeriod}");
        if (await IsSessionTakenAsync(change, id, move)) return (null, new(409, "Buổi học này đã có đơn đổi lịch khác."));
        return await CheckTimeAsync(change, id, move) is { } clash ? (null, clash) : (move, null);
    }

    /// <summary>Things change while a request waits, so every approval looks at the timetable of that moment.</summary>
    internal async Task<Refusal?> CheckAgainAsync(Change change, Guid id)
    {
        var move = (await FindAsync(change.Connection, change.Transaction, id, change.Ct))!;
        var sessions = await timetable.FindSessionsAsync(change.Connection, change.Transaction, move.SemesterId, VietnamDate.Weekday(move.OldDate), move.OldFirstPeriod, move.OldFirstPeriod, change.Ct);
        if (!sessions.Any(item => item.Class.ClassCode == move.ClassCode && item.Session.FirstPeriod == move.OldFirstPeriod))
            return new(409, "Thời khóa biểu của lớp đã đổi sau khi gửi đơn nên buổi học cũ không còn. Hãy từ chối để người tạo gửi đơn mới.");
        return await CheckTimeAsync(change, id, move);
    }

    /// <summary>A cancelled change gives the session its old time back, which somebody else may have taken since.</summary>
    internal async Task<Refusal?> CheckReturnAsync(Change change, Guid id)
    {
        var move = (await FindAsync(change.Connection, change.Transaction, id, change.Ct))!;
        var sessions = await timetable.FindSessionsAsync(change.Connection, change.Transaction, move.SemesterId, VietnamDate.Weekday(move.OldDate), move.OldFirstPeriod, move.OldFirstPeriod, change.Ct);
        var old = sessions.FirstOrDefault(item => item.Class.ClassCode == move.ClassCode && item.Session.FirstPeriod == move.OldFirstPeriod);
        if (old is null) return null;
        var clash = await CheckTimeAsync(change, id, move with
        {
            NewDate = move.OldDate,
            NewFirstPeriod = move.OldFirstPeriod,
            NewLastPeriod = move.OldLastPeriod,
            NewRoom = old.Session.Room,
        });
        return clash is null ? null : new(409, $"Buổi học chưa trở về lịch cũ được. {clash.Message}");
    }

    /// <summary>Changes onto the same day wait for each other, so two of them never take the same time.</summary>
    private async Task<Refusal?> CheckTimeAsync(Change change, Guid? id, ClassChange move)
    {
        await days.HoldAsync(change, move.NewDate);
        return (await clashes.FindAsync(change.Connection, change.Transaction, id, move, change.Ct)).Refusal;
    }

    internal static async Task SaveAsync(Change change, Guid id, ClassChange move)
    {
        await using var command = change.CreateCommand("""
            INSERT INTO class_changes (request_id,semester_id,class_code,old_date,old_first_period,old_last_period,
                new_date,new_first_period,new_last_period,new_room)
            VALUES (@id,@semester,@class,@oldDate,@oldFirst,@oldLast,@newDate,@newFirst,@newLast,@room)
            ON CONFLICT (request_id) DO UPDATE SET semester_id=excluded.semester_id,class_code=excluded.class_code,
                old_date=excluded.old_date,old_first_period=excluded.old_first_period,old_last_period=excluded.old_last_period,
                new_date=excluded.new_date,new_first_period=excluded.new_first_period,new_last_period=excluded.new_last_period,
                new_room=excluded.new_room,updated_at=clock_timestamp()
            """);
        command.Parameters.AddWithValue("id", id);
        command.Parameters.AddWithValue("semester", move.SemesterId);
        command.Parameters.AddWithValue("class", move.ClassCode);
        command.Parameters.AddWithValue("oldDate", move.OldDate);
        command.Parameters.AddWithValue("oldFirst", move.OldFirstPeriod);
        command.Parameters.AddWithValue("oldLast", move.OldLastPeriod);
        command.Parameters.AddWithValue("newDate", move.NewDate);
        command.Parameters.AddWithValue("newFirst", move.NewFirstPeriod);
        command.Parameters.AddWithValue("newLast", move.NewLastPeriod);
        command.Parameters.AddWithValue("room", move.NewRoom);
        await command.ExecuteNonQueryAsync(change.Ct);
    }

    internal static async Task<ClassChange?> FindAsync(NpgsqlConnection connection, NpgsqlTransaction transaction, Guid id, CancellationToken ct)
    {
        await using var command = new NpgsqlCommand($"""
            SELECT {Columns} FROM class_changes c JOIN semesters t ON t.id=c.semester_id WHERE c.request_id=@id
            """, connection, transaction);
        command.Parameters.AddWithValue("id", id);
        return (await Sql.ReadAllAsync(command, Read, ct)).SingleOrDefault();
    }

    private static ClassChange Read(NpgsqlDataReader row) => new(row.GetGuid(0), row.GetString(1), row.GetString(2),
        row.GetFieldValue<DateOnly>(3), row.GetInt16(4), row.GetInt16(5), row.GetFieldValue<DateOnly>(6), row.GetInt16(7),
        row.GetInt16(8), row.GetString(9));

    /// <summary>Several lecturers, also of two faculties, can teach one class. Its code is unique in a semester.</summary>
    private static async Task<bool> IsSessionTakenAsync(Change change, Guid? id, ClassChange move)
    {
        await using var command = change.CreateCommand("""
            SELECT EXISTS (SELECT 1 FROM class_changes c JOIN requests r ON r.id=c.request_id
                WHERE r.id IS DISTINCT FROM @id AND r.status IN ('PENDING','APPROVED')
                    AND c.semester_id=@semester AND c.class_code=@class AND c.old_date=@oldDate AND c.old_first_period=@oldFirst)
            """);
        Sql.AddId(command, "id", id);
        command.Parameters.AddWithValue("semester", move.SemesterId);
        command.Parameters.AddWithValue("class", move.ClassCode);
        command.Parameters.AddWithValue("oldDate", move.OldDate);
        command.Parameters.AddWithValue("oldFirst", move.OldFirstPeriod);
        return (bool)(await command.ExecuteScalarAsync(change.Ct))!;
    }
}
