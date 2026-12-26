using Fms.EOffice.Interfaces;
using Fms.Labs.Models;
using Fms.Shared.Http;
using Fms.Shared.Infrastructure;
using Fms.Shared.Interfaces;
using Npgsql;
using static Fms.Labs.Data.LabChanges;

namespace Fms.Labs.Data;

internal sealed class BookingChanges(LabChanges changes, IClassDay days, LabClashes clashes)
{
    internal const string Table = "lab_bookings";
    private static readonly Refusal NoApprover = new(409, "Khoa chưa có người duyệt lịch phòng Lab. Admin IT cần cấp vai trò Giáo vụ Khoa hoặc Phó Trưởng khoa mảng Cơ sở vật chất.");

    internal sealed record Result(Guid? Id, IReadOnlyList<string> Warnings, Refusal? Refusal)
    {
        internal static Result Deny(Refusal refusal) => new(null, [], refusal);
    }

    private sealed record Booking(Guid Author, Guid Faculty, Guid? Reviewer, BookingInput Input, string Status, string? ReviewNote,
        DateOnly Today)
    {
        internal object Values => new { Input.RoomId, Input.UsedOn, Input.FirstPeriod, Input.LastPeriod, Input.Purpose, Input.PeopleCount, Status };
    }

    internal async Task<Result> SaveAsync(Guid? id, BookingInput input, LabScope scope, Actor actor, CancellationToken ct)
    {
        await using var change = await changes.StartAsync(actor, ct);
        Booking? old = null;
        if (id is { } existing)
        {
            old = await LockAsync(change, scope, existing);
            if (old is null) return Result.Deny(LabRules.Missing);
            if (!LabRules.CanChangeBooking(scope, old.Author)) return Result.Deny(Refusal.NotAllowed);
            if (new VersionCheck(input.Version).Check(old.Input.Version!.Value) is { } stale) return Result.Deny(stale);
            if (!LabRules.MayEdit(old.Status)) return Result.Deny(LabRules.BookingState);
        }

        var room = await RoomChanges.LockAsync(change, scope, input.RoomId);
        if (room is null || (old is not null && old.Faculty != room.FacultyId)) return Result.Deny(LabRules.Missing);
        await days.HoldAsync(change, input.UsedOn);
        var today = old?.Today ?? await TodayAsync(change);
        var purpose = InputText.Trim(input.Purpose);
        if (input.UsedOn < today) return Result.Deny(new(400, "Ngày sử dụng phải từ hôm nay trở đi."));
        if (input.FirstPeriod is < 1 or > 20 || input.LastPeriod < input.FirstPeriod || input.LastPeriod > 20)
            return Result.Deny(new(400, "Tiết sử dụng phải từ 1 đến 20 và theo đúng thứ tự."));
        if (!InputText.HasLength(purpose, 2, 500) || input.PeopleCount < 1)
            return Result.Deny(new(400, "Mục đích cần từ 2 đến 500 ký tự và số người ít nhất 1."));
        if (CheckRoom(room, input.PeopleCount) is { } wrong) return Result.Deny(wrong);

        var author = old?.Author ?? scope.Person;
        var approvers = await ApproversAsync(change, room.FacultyId);
        Guid? department = null;
        if (old is null)
        {
            (department, var denied) = await AuthorDepartment.FindAsync(change, scope.Role, scope.Faculty, scope.Active.DepartmentId);
            if (denied is not null) return Result.Deny(denied);
            if (!approvers.Any(person => person != author)) return Result.Deny(NoApprover);
        }

        var conflicts = await clashes.CheckAsync(change.Connection, change.Transaction, id, author, room.Code, input.UsedOn,
            input.FirstPeriod, input.LastPeriod, ct);
        if (conflicts.Refusal is { } clash) return Result.Deny(clash);

        var key = id ?? Guid.NewGuid();
        await using var command = change.CreateCommand(old is null ? """
            INSERT INTO lab_bookings (id,room_id,used_on,first_period,last_period,booked_by,department_id,purpose,people_count)
            VALUES (@id,@room,@day,@first,@last,@author,@department,@purpose,@people)
            """ : """
            UPDATE lab_bookings SET room_id=@room,used_on=@day,first_period=@first,last_period=@last,purpose=@purpose,
                people_count=@people,updated_at=clock_timestamp() WHERE id=@id
            """);
        command.Parameters.AddWithValue("id", key);
        command.Parameters.AddWithValue("room", room.Id);
        command.Parameters.AddWithValue("day", input.UsedOn);
        command.Parameters.AddWithValue("first", input.FirstPeriod);
        command.Parameters.AddWithValue("last", input.LastPeriod);
        command.Parameters.AddWithValue("author", author);
        Sql.AddId(command, "department", department);
        command.Parameters.AddWithValue("purpose", purpose!);
        command.Parameters.AddWithValue("people", input.PeopleCount);
        await command.ExecuteNonQueryAsync(ct);

        var action = old is null ? "created" : "edited";
        await change.RecordAsync($"lab_booking.{action}", Table, key, old?.Values,
            new { input.RoomId, input.UsedOn, input.FirstPeriod, input.LastPeriod, purpose, input.PeopleCount, status = "PENDING" });
        var recipients = approvers.Where(person => person != author);
        await change.NotifyAsync(old is null ? "lab_booking.waiting" : "lab_booking.edited", Table, key,
            old is null ? recipients : recipients.Append(author));
        await change.CommitAsync();
        return new(key, conflicts.Waiting, null);
    }

    internal async Task<Refusal?> DecideAsync(Guid id, VersionCheck version, ReasonInput? rejection, bool cancel, LabScope scope,
        Actor actor, CancellationToken ct)
    {
        await using var change = await changes.StartAsync(actor, ct);
        var booking = await LockAsync(change, scope, id);
        if (booking is null) return LabRules.Missing;
        if (cancel ? !LabRules.CanChangeBooking(scope, booking.Author) : !LabRules.CanDecide(scope)) return Refusal.NotAllowed;
        if (!cancel && booking.Author == scope.Person) return LabRules.SelfReview;
        if (version.Check(booking.Input.Version!.Value) is { } stale) return stale;
        if (cancel ? !LabRules.MayCancel(booking.Status, booking.Input.UsedOn, booking.Today) : !LabRules.MayEdit(booking.Status))
            return LabRules.BookingState;
        string? reason = null;
        if (rejection is not null && !rejection.TryRead(out reason)) return new(400, ReasonInput.Problem);

        if (!cancel && rejection is null)
        {
            if (await ApproveAsync(change, scope, id, booking) is { } refusal) return refusal;
        }
        else if (cancel)
            await ExecuteAsync(change, "UPDATE lab_bookings SET status='CANCELLED',updated_at=clock_timestamp() WHERE id=@id", id);
        else
            await ExecuteAsync(change, """
                UPDATE lab_bookings SET status='REJECTED',reviewed_by=@reviewer,reviewed_at=clock_timestamp(),review_note=@reason,
                    updated_at=clock_timestamp() WHERE id=@id
                """, id, ("reviewer", scope.Person), ("reason", reason!));

        var action = cancel ? "cancelled" : rejection is null ? "approved" : "rejected";
        await change.RecordAsync($"lab_booking.{action}", Table, id, new { booking.Status, booking.ReviewNote },
            new { status = action.ToUpperInvariant(), reviewNote = reason ?? booking.ReviewNote });
        IEnumerable<Guid> recipients = [booking.Author];
        if (cancel)
            recipients = booking.Reviewer is { } reviewer ? recipients.Append(reviewer)
                : recipients.Concat(await ApproversAsync(change, booking.Faculty));
        await change.NotifyAsync($"lab_booking.{action}", Table, id, recipients);
        await change.CommitAsync();
        return null;
    }

    private async Task<Refusal?> ApproveAsync(Change change, LabScope scope, Guid id, Booking booking)
    {
        var input = booking.Input;
        var room = (await RoomChanges.LockAsync(change, scope, input.RoomId))!;
        await days.HoldAsync(change, input.UsedOn);
        if (input.UsedOn < booking.Today) return LabRules.Past;
        if (CheckRoom(room, input.PeopleCount) is { } wrong) return wrong;
        var conflicts = await clashes.CheckAsync(change.Connection, change.Transaction, id, booking.Author, room.Code,
            input.UsedOn, input.FirstPeriod, input.LastPeriod, change.Ct);
        if (conflicts.Refusal is { } clash) return clash;

        await change.Transaction.SaveAsync("approve_booking", change.Ct);
        try
        {
            await ExecuteAsync(change, """
                UPDATE lab_bookings SET status='APPROVED',reviewed_by=@reviewer,reviewed_at=clock_timestamp(),
                    updated_at=clock_timestamp() WHERE id=@id
                """, id, ("reviewer", scope.Person));
            return null;
        }
        catch (PostgresException error) when (error.ConstraintName == "lab_bookings_no_overlap")
        {
            await change.Transaction.RollbackAsync("approve_booking", change.Ct);
            var current = await clashes.CheckAsync(change.Connection, change.Transaction, id, booking.Author, room.Code,
                input.UsedOn, input.FirstPeriod, input.LastPeriod, change.Ct);
            return current.Refusal ?? new(409, $"Phòng {room.Code} đã có lịch đặt được duyệt ({VietnamDate.PeriodRange(input.UsedOn, input.FirstPeriod, input.LastPeriod)}).");
        }
    }

    private static Task<Booking?> LockAsync(Change change, LabScope scope, Guid id) =>
        FindAsync(change, scope, id, $"""
            SELECT b.booked_by,r.faculty_id,b.reviewed_by,b.room_id,b.used_on,b.first_period,b.last_period,b.purpose,b.people_count,
                b.updated_at,b.status,b.review_note,{VietnamDate.Today}
            FROM lab_bookings b JOIN lab_rooms r ON r.id=b.room_id WHERE b.id=@id AND {LabScope.Bookings} FOR UPDATE OF b
            """, row => new Booking(row.GetGuid(0), row.GetGuid(1), Sql.ReadValue<Guid>(row, 2),
                new(row.GetGuid(3), row.GetFieldValue<DateOnly>(4), row.GetInt16(5), row.GetInt16(6), row.GetString(7), row.GetInt32(8),
                    row.GetFieldValue<DateTimeOffset>(9)), row.GetString(10), Sql.ReadText(row, 11), row.GetFieldValue<DateOnly>(12)));

    private static Refusal? CheckRoom(RoomChanges.Room room, int people) =>
        !room.InUse ? LabRules.Stopped : people > room.Capacity ? LabRules.TooSmall(room.Capacity) : null;

    internal static async Task<List<Guid>> ApproversAsync(Change change, Guid faculty)
    {
        await using var command = change.CreateCommand($"""
            SELECT DISTINCT u.id FROM assignments a JOIN users u ON u.id=a.user_id
            WHERE a.faculty_id=@faculty AND u.status='ACTIVE' AND {LabRules.Approvers}
            """);
        command.Parameters.AddWithValue("faculty", faculty);
        return await Sql.ReadAllAsync(command, row => row.GetGuid(0), change.Ct);
    }

    private static async Task<DateOnly> TodayAsync(Change change)
    {
        await using var command = change.CreateCommand($"SELECT {VietnamDate.Today}");
        return (await Sql.ReadAllAsync(command, row => row.GetFieldValue<DateOnly>(0), change.Ct)).Single();
    }
}
