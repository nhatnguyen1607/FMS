using System.Globalization;
using Fms.EOffice.Models;
using Fms.Shared.Http;
using Fms.Shared.Infrastructure;
using Fms.Teaching.Interfaces;
using Npgsql;

namespace Fms.EOffice.Data;

internal sealed class ClassChanges(ILecturerTimetable timetable)
{
    private const string Columns = """
        c.semester_id,t.code,c.class_code,c.old_date,c.old_first_period,c.old_last_period,
        c.new_date,c.new_first_period,c.new_last_period,c.new_room
        """;

    internal async Task<(ClassChange? Move, Refusal? Refusal)> CheckAsync(Change change, Guid author, Guid faculty,
        Guid? id, ProposedClassChange input)
    {
        await change.LockTextAsync($"request-timetable:{author}");
        var classes = await timetable.ReadAsync(author, input.SemesterId, change.Ct);
        var taught = classes.FirstOrDefault(item => item.ClassCode == input.ClassCode);
        if (taught is null) return (null, new(400, "Hãy chọn một lớp bạn đang dạy."));

        await using var dates = change.CreateCommand(RequestSql.SemesterById);
        var semester = (await RequestSql.ReadSemesterAsync(dates, input.SemesterId, change.Ct))!;
        var session = input.OldDate is { } day && semester.Includes(day)
            ? taught.Sessions.FirstOrDefault(session => session.Weekday == Weekday(day) && session.FirstPeriod == input.OldFirstPeriod)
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
        if (move.OldDate == newDate && move.OldFirstPeriod == first && move.OldLastPeriod == last && session.Room == move.NewRoom)
            return (null, new(400, "Lịch mới phải khác lịch cũ."));

        await change.LockTextAsync($"request-session:{faculty}:{move.SemesterId}:{move.ClassCode}:{move.OldDate:O}:{move.OldFirstPeriod}");
        if (await IsSessionTakenAsync(change, faculty, id, move)) return (null, new(409, "Buổi học này đã có đơn đổi lịch khác."));
        var moves = await FindMovesAsync(change, author, faculty, id, move);

        foreach (var item in classes)
        {
            foreach (var weekly in item.Sessions.Where(weekly => weekly.Weekday == Weekday(newDate) &&
                         weekly.FirstPeriod <= last && weekly.LastPeriod >= first))
            {
                if (IsMoved(move, item, weekly, newDate, move.SemesterId) ||
                    moves.Any(other => other.Approved && IsMoved(other.Move, item, weekly, newDate, move.SemesterId))) continue;
                return (null, Busy(item.ClassCode, weekly.Room, newDate, weekly.FirstPeriod, weekly.LastPeriod));
            }
        }

        var clash = moves.Where(other => other.Own).Select(other => other.Move).FirstOrDefault(other =>
            other.NewDate == newDate && other.NewFirstPeriod <= last && other.NewLastPeriod >= first);
        return clash is null ? (move, null) : (null, Busy(clash.ClassCode, clash.NewRoom, newDate, clash.NewFirstPeriod, clash.NewLastPeriod));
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

    /// <summary>Several lecturers can teach one class, so requests of the whole faculty count.</summary>
    private static async Task<bool> IsSessionTakenAsync(Change change, Guid faculty, Guid? id, ClassChange move)
    {
        await using var command = change.CreateCommand("""
            SELECT EXISTS (SELECT 1 FROM class_changes c JOIN requests r ON r.id=c.request_id
                WHERE r.faculty_id=@faculty AND r.id IS DISTINCT FROM @id AND r.status IN ('PENDING','APPROVED')
                    AND c.semester_id=@semester AND c.class_code=@class AND c.old_date=@oldDate AND c.old_first_period=@oldFirst)
            """);
        command.Parameters.AddWithValue("faculty", faculty);
        Sql.AddId(command, "id", id);
        command.Parameters.AddWithValue("semester", move.SemesterId);
        command.Parameters.AddWithValue("class", move.ClassCode);
        command.Parameters.AddWithValue("oldDate", move.OldDate);
        command.Parameters.AddWithValue("oldFirst", move.OldFirstPeriod);
        return (bool)(await command.ExecuteScalarAsync(change.Ct))!;
    }

    /// <summary>The moves of the author onto the new day, and the approved ones of the faculty that free a session on it.</summary>
    private static async Task<List<(ClassChange Move, bool Approved, bool Own)>> FindMovesAsync(Change change, Guid author, Guid faculty,
        Guid? id, ClassChange move)
    {
        await using var command = change.CreateCommand($"""
            SELECT {Columns},r.status='APPROVED',r.created_by=@author
            FROM class_changes c JOIN semesters t ON t.id=c.semester_id JOIN requests r ON r.id=c.request_id
            WHERE r.id IS DISTINCT FROM @id AND (
                (r.created_by=@author AND r.status IN ('PENDING','APPROVED') AND c.new_date=@newDate)
                OR (r.faculty_id=@faculty AND r.status='APPROVED' AND c.old_date=@newDate))
            ORDER BY c.new_first_period,r.id
            """);
        command.Parameters.AddWithValue("author", author);
        command.Parameters.AddWithValue("faculty", faculty);
        Sql.AddId(command, "id", id);
        command.Parameters.AddWithValue("newDate", move.NewDate);
        return await Sql.ReadAllAsync(command, row => (Read(row), row.GetBoolean(10), row.GetBoolean(11)), change.Ct);
    }

    private static bool IsMoved(ClassChange move, TaughtClass item, WeeklySession session, DateOnly day, Guid semester) =>
        move.SemesterId == semester && move.ClassCode == item.ClassCode && move.OldDate == day && move.OldFirstPeriod == session.FirstPeriod;

    private static int Weekday(DateOnly day) => day.DayOfWeek == DayOfWeek.Sunday ? 7 : (int)day.DayOfWeek;

    private static Refusal Busy(string code, string room, DateOnly day, int first, int last) =>
        new(409, $"Bạn đã có lịch dạy lớp {code} tại phòng {room} ({day.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture)}, tiết {first}–{last}).");
}
