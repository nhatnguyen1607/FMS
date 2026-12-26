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

    internal async Task<(ClassChange? Move, Refusal? Refusal)> CheckAsync(Change change, Guid author, Guid? id,
        ProposedClassChange input)
    {
        // Everybody in the same order, so that two changes never wait for each other.
        var lecturers = await timetable.FindLecturersAsync(input.ClassCode ?? "", input.SemesterId, change.Ct);
        foreach (var lecturer in lecturers) await change.LockTextAsync($"request-timetable:{lecturer.Id}");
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

        await change.LockTextAsync($"request-session:{move.SemesterId}:{move.ClassCode}:{move.OldDate:O}:{move.OldFirstPeriod}");
        if (await IsSessionTakenAsync(change, id, move)) return (null, new(409, "Buổi học này đã có đơn đổi lịch khác."));
        if (await FindClashAsync(change, author, classes, id, move) is { } own) return (null, DescribeOwn(own, author));
        foreach (var lecturer in lecturers.Where(lecturer => lecturer.Id != author))
        {
            var taughtByOther = await timetable.ReadAsync(lecturer.Id, input.SemesterId, change.Ct);
            if (await FindClashAsync(change, lecturer.Id, taughtByOther, id, move) is { } other) return (null, DescribeOther(other, lecturer.Name));
        }
        return (move, null);
    }

    /// <summary>What a lecturer already has at the new time. AskedBy is empty when it is certain, and names who asked when it still waits.</summary>
    private sealed record Clash(string ClassCode, string Room, DateOnly Day, int First, int Last, Guid? AskedBy = null);

    private static async Task<Clash?> FindClashAsync(Change change, Guid lecturer, IReadOnlyList<TaughtClass> classes, Guid? id, ClassChange move)
    {
        var moves = await FindMovesAsync(change, lecturer, [.. classes.Select(item => item.ClassCode)], id, move);
        foreach (var item in classes)
        {
            foreach (var weekly in item.Sessions.Where(weekly => weekly.Weekday == Weekday(move.NewDate) &&
                         weekly.FirstPeriod <= move.NewLastPeriod && weekly.LastPeriod >= move.NewFirstPeriod))
            {
                if (IsMoved(move, item, weekly, move.NewDate, move.SemesterId) ||
                    moves.Any(other => other.AskedBy is null && IsMoved(other.Move, item, weekly, move.NewDate, move.SemesterId))) continue;
                return new(item.ClassCode, weekly.Room, move.NewDate, weekly.FirstPeriod, weekly.LastPeriod);
            }
        }
        return moves
            .Where(other => other.Move.NewDate == move.NewDate && other.Move.NewFirstPeriod <= move.NewLastPeriod &&
                other.Move.NewLastPeriod >= move.NewFirstPeriod)
            .Select(other => new Clash(other.Move.ClassCode, other.Move.NewRoom, move.NewDate, other.Move.NewFirstPeriod, other.Move.NewLastPeriod,
                other.AskedBy))
            .FirstOrDefault();
    }

    /// <summary>A request that somebody else still waits for stays private, so its time and room are not named.</summary>
    private static Refusal DescribeOwn(Clash clash, Guid author) => new(409, clash.AskedBy is null || clash.AskedBy == author
        ? $"Bạn đã có lịch dạy lớp {clash.ClassCode} tại phòng {clash.Room} ({DescribeTime(clash)})."
        : $"Lớp {clash.ClassCode} bạn cùng dạy đang có đơn xin đổi sang giờ này.");

    private static Refusal DescribeOther(Clash clash, string name) => new(409, clash.AskedBy is null
        ? $"{name} cùng dạy lớp này và đã có lịch dạy lớp {clash.ClassCode} ({DescribeTime(clash)})."
        : $"{name} cùng dạy lớp này và không trống lịch vào giờ mới.");

    private static string DescribeTime(Clash clash) =>
        $"{clash.Day.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture)}, tiết {clash.First}–{clash.Last}";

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

    /// <summary>The moves onto the new day that a lecturer asked for or whose class they teach, and the approved ones that free a session on it.</summary>
    private static async Task<List<(ClassChange Move, Guid? AskedBy)>> FindMovesAsync(Change change, Guid lecturer, string[] classes,
        Guid? id, ClassChange move)
    {
        await using var command = change.CreateCommand($"""
            SELECT {Columns},CASE WHEN r.status='PENDING' THEN r.created_by END
            FROM class_changes c JOIN semesters t ON t.id=c.semester_id JOIN requests r ON r.id=c.request_id
            WHERE r.id IS DISTINCT FROM @id AND (
                (r.status IN ('PENDING','APPROVED') AND c.new_date=@newDate
                    AND (r.created_by=@lecturer OR (c.semester_id=@semester AND c.class_code=ANY(@classes))))
                OR (r.status='APPROVED' AND c.old_date=@newDate AND c.semester_id=@semester AND c.class_code=ANY(@classes)))
            ORDER BY c.new_first_period,r.id
            """);
        command.Parameters.AddWithValue("lecturer", lecturer);
        command.Parameters.AddWithValue("semester", move.SemesterId);
        command.Parameters.AddWithValue("classes", classes);
        Sql.AddId(command, "id", id);
        command.Parameters.AddWithValue("newDate", move.NewDate);
        return await Sql.ReadAllAsync(command, row => (Read(row), Sql.ReadValue<Guid>(row, 10)), change.Ct);
    }

    private static bool IsMoved(ClassChange move, TaughtClass item, WeeklySession session, DateOnly day, Guid semester) =>
        move.SemesterId == semester && move.ClassCode == item.ClassCode && move.OldDate == day && move.OldFirstPeriod == session.FirstPeriod;

    private static int Weekday(DateOnly day) => day.DayOfWeek == DayOfWeek.Sunday ? 7 : (int)day.DayOfWeek;
}
