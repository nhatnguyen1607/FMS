using Fms.EOffice.Endpoints;
using Fms.EOffice.Models;
using Fms.Files.Interfaces;
using Fms.Shared.Http;
using Fms.Shared.Infrastructure;
using Fms.Shared.Interfaces;
using Npgsql;
using NpgsqlTypes;
using static Fms.EOffice.Data.RequestChanges;

namespace Fms.EOffice.Data;

internal sealed class RequestStore(RequestChanges changes, ClassChanges classes, IFileStore files)
{
    internal async Task<(Guid? Id, Refusal? Refusal)> CreateAsync(RequestInput input, UploadedFile? upload, RequestScope scope,
        Actor actor, CancellationToken ct)
    {
        if (!RequestKind.For(scope.Role).Contains(input.Kind))
            return (null, new(400, "Hãy chọn loại đơn phù hợp với vai trò của bạn."));
        if (upload is not null && CheckAttachmentForm(input) is { } invalid) return (null, invalid);
        await using var file = upload is null ? null : await files.PrepareAsync(upload, ct);
        await using var change = await changes.StartAsync(actor, ct);
        var (department, denied) = await ReadAuthorScopeAsync(change, scope);
        if (denied is not null) return (null, denied);
        var (content, move, refusal) = await ReadAsync(change, input, input.Kind, scope.Person, scope.Faculty!.Value, null);
        if (refusal is not null) return (null, refusal);
        if (file is not null) await file.AddRowAsync(change);
        await using var command = change.CreateCommand("""
            INSERT INTO requests (kind,created_by,faculty_id,department_id,title,content,starts_on,ends_on,student_id,amount,file_id)
            VALUES (@kind,@author,@faculty,@department,@title,@content,@startsOn,@endsOn,@student,@amount,@file) RETURNING id
            """);
        command.Parameters.AddWithValue("kind", input.Kind);
        command.Parameters.AddWithValue("author", scope.Person);
        command.Parameters.AddWithValue("faculty", scope.Faculty.Value);
        Sql.AddId(command, "department", department);
        AddContent(command, content!, file?.Id);
        var id = (Guid)(await command.ExecuteScalarAsync(ct))!;
        if (move is not null) await ClassChanges.SaveAsync(change, id, move);
        await change.RecordAsync("request.created", RequestChanges.Table, id, null,
            new { input.Kind, status = RequestStatus.Draft });
        var facts = new RequestFacts(id, input.Kind, RequestStatus.Draft, scope.Person, scope.Faculty.Value, department, false, null);
        if (input.Submit && await RequestWorkflow.SubmitAsync(change, facts, new(content!, move, file?.Id)) is { } failure) return (null, failure);
        await change.CommitAsync();
        file?.Keep();
        return (id, null);
    }

    private static Refusal? CheckAttachmentForm(RequestInput input)
    {
        if (input.Read(input.Kind).Refusal is { } invalid) return invalid;
        if (input.Kind != RequestKind.ClassChange) return null;

        // Reject malformed fields before writing. ClassChanges checks the actual timetable under lock.
        var move = input.ReadClassChange();
        if (move.SemesterId == Guid.Empty || move.ClassCode is null)
            return new(400, "Hãy chọn một lớp bạn đang dạy.");
        if (move.OldDate is null || move.OldFirstPeriod is null)
            return new(400, "Ngày học cũ không khớp với thời khóa biểu của lớp.");
        if (move.NewDate is null) return new(400, "Ngày học mới phải nằm trong học kỳ.");
        if (move.NewFirstPeriod is not { } first || move.NewLastPeriod is not { } last || last < first)
            return new(400, "Tiết học mới phải từ 1 đến 20 và theo đúng thứ tự.");
        if (!InputText.HasLength(move.NewRoom, 1, 50))
            return new(400, "Phòng học mới cần từ 1 đến 50 ký tự.");
        return null;
    }

    internal async Task<Refusal?> EditAsync(Guid id, RequestInput input, UploadedFile? upload, RequestScope scope, Actor actor,
        CancellationToken ct)
    {
        // The stored kind determines the remaining fields. Only title and content apply to every edit.
        if (upload is not null && input.Read(string.Empty).Refusal is { } invalid) return invalid;
        if (upload is not null && input.Version.Read is null) return Refusal.Outdated;
        await using var file = upload is null ? null : await files.PrepareAsync(upload, ct);
        var failure = await changes.RunAsync(id, input.Version, scope, actor, RequestRules.Edit, async (change, record) =>
        {
            var facts = record.Facts;
            var (content, move, refusal) = await ReadAsync(change, input, facts.Kind, facts.Author, facts.Faculty, id);
            if (refusal is not null) return refusal;
            if (file is not null) await file.AddRowAsync(change);
            var fileId = file?.Id ?? (input.RemoveFile ? null : record.FileId);
            var oldMove = move is null ? null : await ClassChanges.FindAsync(change.Connection, change.Transaction, id, ct);
            await using var command = change.CreateCommand("""
                UPDATE requests SET title=@title,content=@content,starts_on=@startsOn,ends_on=@endsOn,student_id=@student,
                    amount=@amount,file_id=@file
                WHERE id=@id
                """);
            command.Parameters.AddWithValue("id", id);
            AddContent(command, content!, fileId);
            await command.ExecuteNonQueryAsync(ct);
            if (move is not null) await ClassChanges.SaveAsync(change, id, move);
            await RecordEditAsync(change, facts, new(record.Content, oldMove, record.FileId), new(content!, move, fileId));
            await change.NotifyAsync("request.edited", RequestChanges.Table, id, [facts.Author]);
            if (facts.Current is { } step)
                await change.NotifyAsync("request.waiting_edited", RequestChanges.Table, id, await RequestWorkflow.RecipientsAsync(change, facts, step.Role));
            if (!input.Submit || facts.Status != RequestStatus.Draft) return null;
            return RequestRules.Submit.Check(facts, scope) ?? await RequestWorkflow.SubmitAsync(change, facts, new(content!, move, fileId));
        }, ct);
        if (failure is null) file?.Keep();
        return failure;
    }

    internal Task<Refusal?> SubmitAsync(Guid id, VersionCheck version, RequestScope scope, Actor actor, CancellationToken ct) =>
        changes.RunAsync(id, version, scope, actor, RequestRules.Submit, async (change, record) =>
        {
            ClassChange? move = null;
            if (record.Facts.Kind == RequestKind.ClassChange)
            {
                var saved = (await ClassChanges.FindAsync(change.Connection, change.Transaction, id, ct))!;
                (move, var refusal) = await classes.CheckAsync(change, record.Facts.Author, id, ProposedClassChange.From(saved));
                if (refusal is not null) return refusal;
                if (move != saved) await ClassChanges.SaveAsync(change, id, move!);
            }
            if (record.Content.StudentId is { } student && await CheckStudentAsync(change, student, record.Facts.Faculty) is { } left) return left;
            return await RequestWorkflow.SubmitAsync(change, record.Facts, new(record.Content, move, record.FileId));
        }, ct);

    internal Task<Refusal?> WithdrawAsync(Guid id, VersionCheck version, RequestScope scope, Actor actor, CancellationToken ct) =>
        changes.RunAsync(id, version, scope, actor, RequestRules.Withdraw, async (change, record) =>
        {
            await SetStatusAsync(change, id, "WITHDRAWN");
            await change.RecordAsync("request.withdrawn", RequestChanges.Table, id, new { record.Facts.Status }, new { status = "WITHDRAWN" });
            if (record.Facts.Current is { } step)
                await change.NotifyAsync("request.withdrawn", RequestChanges.Table, id,
                    await RequestWorkflow.RecipientsAsync(change, record.Facts, step.Role));
            return null;
        }, ct);

    /// <summary>Admin IT reads the history but not the drafts of other people, so it only tells that a draft was edited.</summary>
    private static Task RecordEditAsync(Change change, RequestFacts facts, WrittenRequest old, WrittenRequest next) =>
        facts.Status == RequestStatus.Draft
            ? change.RecordAsync("request.edited", RequestChanges.Table, facts.Id, new { facts.Status }, new { facts.Status })
            : change.RecordAsync("request.edited", RequestChanges.Table, facts.Id,
                new { old.Content, old.ClassChange, old.FileId, facts.Status }, new { next.Content, next.ClassChange, next.FileId, facts.Status });

    private async Task<(RequestContent? Content, ClassChange? Move, Refusal? Refusal)> ReadAsync(Change change,
        RequestInput input, string kind, Guid author, Guid faculty, Guid? id)
    {
        var (content, refusal) = input.Read(kind);
        if (refusal is not null) return (null, null, refusal);
        if (content!.StudentId is { } student && await CheckStudentAsync(change, student, faculty) is { } wrongStudent)
            return (null, null, wrongStudent);
        if (kind != RequestKind.ClassChange) return (content, null, null);
        var (move, wrong) = await classes.CheckAsync(change, author, id, input.ReadClassChange());
        return (content, move, wrong);
    }

    /// <summary>The letter introduces a student to an internship, which is part of the studies.</summary>
    private static async Task<Refusal?> CheckStudentAsync(Change change, Guid student, Guid faculty)
    {
        await using var command = change.CreateCommand(
            $"SELECT {StudentSql.Studying} FROM students WHERE id=@id AND faculty_id=@faculty FOR SHARE");
        command.Parameters.AddWithValue("id", student);
        command.Parameters.AddWithValue("faculty", faculty);
        return await command.ExecuteScalarAsync(change.Ct) switch
        {
            true => null,
            false => new(409, "Sinh viên đã bị buộc thôi học hoặc đã tốt nghiệp nên không lập giấy giới thiệu được."),
            _ => new(400, "Hãy chọn một sinh viên của Khoa."),
        };
    }

    private static async Task<(Guid? Department, Refusal? Refusal)> ReadAuthorScopeAsync(Change change, RequestScope scope)
    {
        if (await RequestWorkflow.IsDeanAsync(change, scope.Person, scope.Faculty!.Value)) return (null, RequestWorkflow.DeanWritesNothing);
        return scope.IsOutsideDepartments ? (null, null) : await AuthorDepartment.FindAsync(change, scope.Role, scope.Faculty, scope.Department);
    }

    private static void AddContent(NpgsqlCommand command, RequestContent content, Guid? file)
    {
        command.Parameters.AddWithValue("title", content.Title);
        command.Parameters.AddWithValue("content", content.Content);
        command.Parameters.AddWithValue("startsOn", NpgsqlDbType.Date, (object?)content.StartsOn ?? DBNull.Value);
        command.Parameters.AddWithValue("endsOn", NpgsqlDbType.Date, (object?)content.EndsOn ?? DBNull.Value);
        command.Parameters.AddWithValue("amount", NpgsqlDbType.Numeric, (object?)content.Amount ?? DBNull.Value);
        Sql.AddId(command, "student", content.StudentId);
        Sql.AddId(command, "file", file);
    }
}
