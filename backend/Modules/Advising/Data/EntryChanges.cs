using Fms.Advising.Models;
using Fms.Files.Interfaces;
using Fms.Shared.Http;
using Fms.Shared.Infrastructure;
using Fms.Shared.Interfaces;
using Npgsql;

namespace Fms.Advising.Data;

internal sealed class EntryChanges(NpgsqlDataSource database, IAuditLog audit, INotificationSender notifications, IFileStore files)
{
    internal const string Table = "advising_entries";
    private sealed record Locked(Guid ClassId, string Kind, Guid Writer, DateTimeOffset Version, EntryText Text, Guid? FileId);

    internal async Task<(Guid? Id, Refusal? Refusal)> CreateAsync(EntryInput input, UploadedFile? upload,
        AdvisingScope scope, Actor actor, CancellationToken ct)
    {
        if (input.ClassId is not { } classId) return (null, new(400, "Hãy chọn một lớp."));
        if (upload is not null && input.Read(input.Kind, DateOnly.MaxValue).Error is { } invalid) return (null, invalid);
        await using var file = upload is null ? null : await files.PrepareAsync(upload, ct);
        await using var change = await Change.StartAsync(database, actor, audit, notifications, ct);
        var access = await LockClassAsync(change, classId, scope);
        if (access is null || !AdvisingRules.CanWrite(scope, access.Adviser)) return (null, Refusal.Missing);
        var (text, refusal) = await ValidateAsync(change, classId, input, input.Kind, access.Today, null);
        if (refusal is not null) return (null, refusal);
        if (file is not null) await file.AddRowAsync(change);
        await using var command = EntryCommand(change, """
            INSERT INTO advising_entries (class_id, kind, held_on, student_id, content, follow_up, file_id, written_by)
            VALUES (@class, @kind, @day, @student, @content, @follow_up, @file, @writer) RETURNING id
            """, text!, file?.Id);
        command.Parameters.AddWithValue("class", classId);
        command.Parameters.AddWithValue("kind", input.Kind);
        command.Parameters.AddWithValue("writer", scope.Person);
        var id = (Guid)(await command.ExecuteScalarAsync(ct))!;
        await change.RecordAsync("advising_entry.created", Table, id, null, Snapshot(text!, file?.Id));
        await change.CommitAsync();
        file?.Keep();
        return (id, null);
    }

    internal async Task<Refusal?> EditAsync(Guid id, EntryInput input, UploadedFile? upload, AdvisingScope scope,
        Actor actor, CancellationToken ct)
    {
        if (upload is not null && input.RemoveFile) return new(400, "Hãy chọn thay hoặc bỏ tệp PDF.");
        if (upload is not null)
        {
            // An edit may omit the kind. The locked entry determines whether a student is required.
            var kind = input.Form.ContainsKey("kind") ? input.Kind
                : string.IsNullOrWhiteSpace(input.Form["studentId"]) ? EntryInput.Meeting : EntryInput.Counselling;
            if (input.Read(kind, DateOnly.MaxValue).Error is { } invalid) return invalid;
        }
        if (upload is not null && input.Version.Read is null) return Refusal.Outdated;
        await using var file = upload is null ? null : await files.PrepareAsync(upload, ct);
        await using var change = await Change.StartAsync(database, actor, audit, notifications, ct);
        var current = await LockEntryAsync(change, id, scope);
        if (current is null) return Refusal.Missing;
        var access = await LockClassAsync(change, current.ClassId, scope);
        if (access is null) return Refusal.Missing;
        if (!AdvisingRules.CanEdit(scope, access.Adviser, current.Writer)) return Refusal.NotAllowed;
        if (input.Version.Check(current.Version) is { } outdated) return outdated;
        if ((input.Form.ContainsKey("classId") && input.ClassId != current.ClassId)
            || (input.Form.ContainsKey("kind") && input.Kind != current.Kind))
            return new(400, "Không thể đổi lớp hoặc loại ghi nhận.");
        var (text, refusal) = await ValidateAsync(change, current.ClassId, input, current.Kind, access.Today, current.Text.StudentId);
        if (refusal is not null) return refusal;
        var retained = input.RemoveFile ? null : current.FileId;
        if (text == current.Text && upload is null && retained == current.FileId) return null;
        if (file is not null) await file.AddRowAsync(change);
        var fileId = file?.Id ?? retained;
        await using var command = EntryCommand(change, """
            UPDATE advising_entries SET held_on=@day, student_id=@student, content=@content, follow_up=@follow_up,
                file_id=@file, updated_at=clock_timestamp() WHERE id=@id
            """, text!, fileId);
        command.Parameters.AddWithValue("id", id);
        await command.ExecuteNonQueryAsync(ct);
        var (old, next) = Changes(current, text!, fileId);
        await change.RecordAsync("advising_entry.edited", Table, id, old, next);
        await change.CommitAsync();
        file?.Keep();
        return null;
    }

    private static async Task<Locked?> LockEntryAsync(Change change, Guid id, AdvisingScope scope)
    {
        await using var command = change.CreateCommand($"""
            SELECT e.class_id, e.kind, e.written_by, e.updated_at, e.held_on, e.student_id, e.content, e.follow_up, e.file_id
            FROM advising_entries e JOIN student_classes c ON c.id=e.class_id {AdvisingScope.CurrentAdviser}
            WHERE e.id=@id AND {AdvisingScope.Classes} FOR UPDATE OF e
            """);
        scope.Add(command);
        command.Parameters.AddWithValue("id", id);
        return (await Sql.ReadAllAsync(command, r => new Locked(r.GetGuid(0), r.GetString(1), r.GetGuid(2),
            r.GetFieldValue<DateTimeOffset>(3), new(r.GetFieldValue<DateOnly>(4), Sql.ReadValue<Guid>(r, 5),
                r.GetString(6), Sql.ReadText(r, 7)), Sql.ReadValue<Guid>(r, 8)), change.Ct)).SingleOrDefault();
    }

    private sealed record ClassAccess(Guid? Adviser, DateOnly Today);

    private static async Task<ClassAccess?> LockClassAsync(Change change, Guid id, AdvisingScope scope)
    {
        await using var @lock = change.CreateCommand("SELECT id FROM student_classes WHERE id=@id AND faculty_id=@faculty FOR UPDATE");
        scope.Add(@lock);
        @lock.Parameters.AddWithValue("id", id);
        if (await @lock.ExecuteScalarAsync(change.Ct) is null) return null;
        await using var read = change.CreateCommand($"""
            SELECT a.lecturer_id, {VietnamDate.Today} FROM student_classes c {AdvisingScope.CurrentAdviser}
            WHERE c.id=@id AND {AdvisingScope.Classes}
            """);
        scope.Add(read);
        read.Parameters.AddWithValue("id", id);
        return (await Sql.ReadAllAsync(read, r => new ClassAccess(Sql.ReadValue<Guid>(r, 0), r.GetFieldValue<DateOnly>(1)),
            change.Ct)).SingleOrDefault();
    }

    private static async Task<(EntryText? Text, Refusal? Error)> ValidateAsync(Change change, Guid classId, EntryInput input,
        string kind, DateOnly today, Guid? previousStudent)
    {
        var result = input.Read(kind, today);
        if (result.Text?.StudentId is not { } student || student == previousStudent) return result;
        await using var command = change.CreateCommand($"SELECT {AdvisingScope.Studying} FROM students s WHERE id=@id AND class_id=@class FOR SHARE");
        command.Parameters.AddWithValue("id", student);
        command.Parameters.AddWithValue("class", classId);
        return await command.ExecuteScalarAsync(change.Ct) switch
        {
            true => result,
            false => (null, AdvisingRules.Left),
            _ => (null, AdvisingRules.WrongStudent)
        };
    }

    private static NpgsqlCommand EntryCommand(Change change, string sql, EntryText text, Guid? file)
    {
        var command = change.CreateCommand(sql);
        command.Parameters.AddWithValue("day", text.HeldOn);
        command.Parameters.AddWithValue("content", text.Content);
        Sql.AddId(command, "student", text.StudentId);
        Sql.AddText(command, "follow_up", text.FollowUp);
        Sql.AddId(command, "file", file);
        return command;
    }

    private static object Snapshot(EntryText text, Guid? fileId) =>
        new { text.HeldOn, text.StudentId, text.Content, text.FollowUp, fileId };

    private static (object Old, object Next) Changes(Locked old, EntryText next, Guid? fileId)
    {
        var before = new Dictionary<string, object?>();
        var after = new Dictionary<string, object?>();
        Compare("heldOn", old.Text.HeldOn, next.HeldOn);
        Compare("studentId", old.Text.StudentId, next.StudentId);
        Compare("content", old.Text.Content, next.Content);
        Compare("followUp", old.Text.FollowUp, next.FollowUp);
        Compare("fileId", old.FileId, fileId);
        return (before, after);

        void Compare(string field, object? previous, object? value)
        {
            if (Equals(previous, value)) return;
            before[field] = previous;
            after[field] = value;
        }
    }
}
