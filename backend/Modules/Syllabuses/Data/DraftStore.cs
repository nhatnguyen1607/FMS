using Fms.Files.Interfaces;
using Fms.Shared.Http;
using Fms.Shared.Infrastructure;
using Fms.Shared.Interfaces;
using Fms.Syllabuses.Models;
using Npgsql;

namespace Fms.Syllabuses.Data;

/// <summary>What the people who write a syllabus do: start a version, correct it and send it to the department head.</summary>
internal sealed class DraftStore(SyllabusChanges changes, IFileStore files)
{
    /// <summary>Two people who start a version of the same course wait for each other, so only the first one gets it.</summary>
    internal async Task<(Guid? Id, Refusal? Refusal)> CreateAsync(Guid courseId, SyllabusContent content, UploadedFile document, SyllabusScope scope,
        Actor actor, CancellationToken ct)
    {
        await using var change = await changes.StartAsync(actor, ct);
        await change.LockTextAsync($"syllabus:{courseId}");
        if (await FindLastVersionAsync(change, courseId, scope) is not var (last, hasOpen)) return (null, SyllabusRules.Missing);
        if (hasOpen) return (null, SyllabusRules.AlreadyOpen);
        if (await CheckContentAsync(change, courseId, last + 1, content) is { } problem) return (null, problem);
        try
        {
            using var file = await files.SaveAsync(change.Connection, change.Transaction, document, change.ActorId, ct);
            await using var command = change.CreateCommand("""
                INSERT INTO syllabuses (course_id,version_no,file_id,change_note,written_by) VALUES (@course,@version,@file,@note,@person) RETURNING id
                """);
            command.Parameters.AddWithValue("course", courseId);
            command.Parameters.AddWithValue("version", last + 1);
            command.Parameters.AddWithValue("file", file.Id);
            Sql.AddText(command, "note", content.ChangeNote);
            command.Parameters.AddWithValue("person", change.ActorId);
            var id = (Guid)(await command.ExecuteScalarAsync(ct))!;
            await AddOutcomesAsync(change, id, content.Outcomes);
            await change.RecordAsync("syllabus.created", SyllabusChanges.Table, id, null, new { courseId, versionNo = last + 1, content, fileId = file.Id });
            await change.CommitAsync();
            file.Keep();
            return (id, null);
        }
        catch (FileRefusedException wrongFile)
        {
            return (null, new(400, wrongFile.Message));
        }
    }

    /// <summary>Without a new file the old one stays. A returned version stays returned until it is sent again.</summary>
    internal async Task<Refusal?> EditAsync(Guid id, SyllabusContent content, UploadedFile? document, VersionCheck version, SyllabusScope scope,
        Actor actor, CancellationToken ct)
    {
        NewFile? file = null;
        try
        {
            var refusal = await changes.RunAsync(id, version, scope, actor, SyllabusRules.CheckEdit, async (change, syllabus) =>
            {
                var previous = await ReadPreviousAsync(change, id);
                if (await CheckContentAsync(change, syllabus.CourseId, previous.Version, content) is { } problem) return problem;
                var outcomes = await SyllabusReader.ReadOutcomesAsync(change.Connection, syllabus.CourseId, ct, id);
                var oldContent = new SyllabusContent(previous.Note, outcomes[id].ToList());
                if (document is not null) file = await files.SaveAsync(change.Connection, change.Transaction, document, change.ActorId, ct);
                await using var command = change.CreateCommand("""
                    UPDATE syllabuses SET change_note=@note, file_id=coalesce(@file,file_id) WHERE id=@id;
                    DELETE FROM course_outcomes WHERE syllabus_id=@id
                    """);
                command.Parameters.AddWithValue("id", id);
                Sql.AddText(command, "note", content.ChangeNote);
                Sql.AddId(command, "file", file?.Id);
                await command.ExecuteNonQueryAsync(ct);
                await AddOutcomesAsync(change, id, content.Outcomes);
                await change.RecordAsync("syllabus.edited", SyllabusChanges.Table, id,
                    new { content = oldContent, previous.FileId }, new { content, fileId = file?.Id ?? previous.FileId });
                return null;
            }, ct);
            if (refusal is null) file?.Keep();
            return refusal;
        }
        catch (FileRefusedException wrongFile)
        {
            return new(400, wrongFile.Message);
        }
        finally
        {
            file?.Dispose();
        }
    }

    internal Task<Refusal?> SubmitAsync(Guid id, VersionCheck version, SyllabusScope scope, Actor actor, CancellationToken ct) =>
        changes.RunAsync(id, version, scope, actor, SyllabusRules.CheckSubmit, async (change, syllabus) =>
        {
            await using var command = change.CreateCommand(
                $"UPDATE syllabuses SET status='{SyllabusStatus.HeadReview}', return_reason=NULL WHERE id=@id");
            command.Parameters.AddWithValue("id", id);
            await command.ExecuteNonQueryAsync(ct);
            await change.RecordAsync("syllabus.submitted", SyllabusChanges.Table, id, new { status = syllabus.Status }, new { status = SyllabusStatus.HeadReview });
            await change.NotifyAsync("syllabus.waiting", SyllabusChanges.Table, id,
                await change.FindPeopleAsync(Change.HeadsOfDepartment, syllabus.DepartmentId));
            return null;
        }, ct);

    /// <summary>Returns null when the course is not in the scope.</summary>
    private static async Task<(int Last, bool HasOpen)?> FindLastVersionAsync(Change change, Guid courseId, SyllabusScope scope)
    {
        await using var command = change.CreateCommand($"""
            SELECT (SELECT coalesce(max(s.version_no),0) FROM syllabuses s WHERE s.course_id=c.id),
                EXISTS (SELECT 1 FROM syllabuses s WHERE s.course_id=c.id AND s.status<>'{SyllabusStatus.Approved}')
            FROM courses c JOIN departments d ON d.id=c.department_id WHERE c.id=@course AND {SyllabusSql.InScope}
            """);
        command.Parameters.AddWithValue("course", courseId);
        SyllabusSql.AddScope(command, scope);
        var found = await Sql.ReadAllAsync(command, reader => (reader.GetInt32(0), reader.GetBoolean(1)), change.Ct);
        return found.Count == 0 ? null : found[0];
    }

    private static async Task<(int Version, string? Note, Guid FileId)> ReadPreviousAsync(Change change, Guid id)
    {
        await using var command = change.CreateCommand("SELECT version_no,change_note,file_id FROM syllabuses WHERE id=@id");
        command.Parameters.AddWithValue("id", id);
        await using var reader = await command.ExecuteReaderAsync(change.Ct);
        await reader.ReadAsync(change.Ct);
        return (reader.GetInt32(0), reader.IsDBNull(1) ? null : reader.GetString(1), reader.GetGuid(2));
    }

    private static async Task<Refusal?> CheckContentAsync(Change change, Guid courseId, int versionNo, SyllabusContent content)
    {
        if (versionNo > 1 && content.ChangeNote is null) return new(400, "Hãy ghi nội dung thay đổi so với phiên bản trước.");
        var links = content.Outcomes.SelectMany(outcome => outcome.Links).Distinct().ToArray();
        await using var command = change.CreateCommand($"""
            SELECT count(*)::int FROM program_outcomes o CROSS JOIN courses c WHERE c.id=@course AND o.id=ANY(@links) AND {SyllabusSql.IsCurrentOutcome}
            """);
        command.Parameters.AddWithValue("course", courseId);
        command.Parameters.AddWithValue("links", links);
        return (int)(await command.ExecuteScalarAsync(change.Ct))! == links.Length
            ? null
            : new(409, "Ma trận có PLO đã đổi hoặc không áp dụng cho học phần này. Hãy tải lại trang rồi chọn lại.");
    }

    private static async Task AddOutcomesAsync(Change change, Guid syllabusId, IReadOnlyList<CourseOutcome> outcomes)
    {
        for (var index = 0; index < outcomes.Count; index++)
        {
            await using var command = change.CreateCommand("""
                WITH added AS (INSERT INTO course_outcomes (syllabus_id,position,code,content) VALUES (@syllabus,@position,@code,@content) RETURNING id)
                INSERT INTO outcome_links (course_outcome_id,program_outcome_id) SELECT added.id,link FROM added CROSS JOIN unnest(@links) link
                """);
            command.Parameters.AddWithValue("syllabus", syllabusId);
            command.Parameters.AddWithValue("position", (short)(index + 1));
            command.Parameters.AddWithValue("code", outcomes[index].Code);
            command.Parameters.AddWithValue("content", outcomes[index].Content);
            command.Parameters.AddWithValue("links", outcomes[index].Links.Distinct().ToArray());
            await command.ExecuteNonQueryAsync(change.Ct);
        }
    }
}
