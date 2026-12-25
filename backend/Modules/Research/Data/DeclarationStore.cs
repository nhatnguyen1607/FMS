using Fms.Files.Interfaces;
using Fms.Lecturers.Interfaces;
using Fms.Research.Models;
using Fms.Shared.Http;
using Fms.Shared.Infrastructure;
using Fms.Shared.Interfaces;
using Npgsql;

namespace Fms.Research.Data;

/// <summary>What lecturers do with their own outputs: declare, correct, link themselves and withdraw.</summary>
internal sealed class DeclarationStore(OutputChanges changes, IFileStore files)
{
    private const string Table = "research_outputs";

    internal async Task<(Guid? Id, Refusal? Refusal)> DeclareAsync(OutputContent content, string role, UploadedFile evidence, Actor actor,
        CancellationToken ct)
    {
        if (OutputRules.CheckAuthors(content.TotalAuthors, [role]) is { } refusal) return (null, refusal);
        await using var change = await changes.StartAsync(actor, ct);
        if (await changes.CheckYearAsync(change, content.AcademicYear, await FindFacultyAsync(change), [change.ActorId]) is { } closed) return (null, closed);
        if (await CheckContentAsync(change, content, null) is { } problem) return (null, problem);
        try
        {
            using var file = await files.SaveAsync(change.Connection, change.Transaction, evidence, change.ActorId, ct);
            var id = await AddOutputAsync(change, content, file.Id);
            await AddAuthorAsync(change, id, role);
            await change.RecordAsync("research.declared", Table, id, null, new { content, role, fileId = file.Id });
            await NotifySecretariesAsync(change, id);
            await change.CommitAsync();
            file.Keep();
            return (id, null);
        }
        catch (FileRefusedException wrongFile)
        {
            return (null, new(400, wrongFile.Message));
        }
    }

    /// <summary>A corrected output waits for the Secretary again. Without a new file the old evidence stays.</summary>
    internal async Task<Refusal?> EditAsync(Guid id, OutputContent content, string role, UploadedFile? evidence, VersionCheck version,
        ResearchScope scope, Actor actor, CancellationToken ct)
    {
        NewFile? file = null;
        try
        {
            var refusal = await changes.RunAsync(id, scope, actor, OutputRules.CheckEdit, async (change, output) =>
            {
                var roles = output.Facts.Authors.Select(author => author.Id == scope.UserId ? role : author.Role).ToList();
                if (OutputRules.CheckAuthors(content.TotalAuthors, roles) is { } wrongAuthors) return wrongAuthors;
                if (await changes.CheckYearAsync(change, output) is { } closed) return closed;
                if (await changes.CheckYearAsync(change, content.AcademicYear, output.Facts.FacultyId, output.Facts.Authors.Select(author => author.Id))
                    is { } newYearClosed) return newYearClosed;
                if (await CheckContentAsync(change, content, id) is { } problem) return problem;
                if (evidence is not null) file = await files.SaveAsync(change.Connection, change.Transaction, evidence, change.ActorId, ct);
                await UpdateOutputAsync(change, id, content, file?.Id);
                await UpdateRoleAsync(change, id, role);
                await change.RecordAsync("research.edited", Table, id, new { output.Content, output.Facts.Status, output.Facts.Authors },
                    new { content, status = OutputStatus.Pending, role, fileId = file?.Id });
                if (output.Facts.Status == OutputStatus.Rejected) await NotifySecretariesAsync(change, id);
                return null;
            }, ct, version);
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

    internal Task<Refusal?> JoinAsync(Guid id, string role, ResearchScope scope, Actor actor, CancellationToken ct) =>
        changes.RunJoinAsync(id, scope, actor, async (change, output) =>
        {
            string[] roles = [.. output.Facts.Authors.Select(author => author.Role), role];
            if (OutputRules.CheckAuthors(output.Facts.TotalAuthors, roles) is { } refusal) return refusal;
            if (await changes.CheckYearAsync(change, output.Content.AcademicYear, output.Facts.FacultyId, [change.ActorId]) is { } closed) return closed;
            await AddAuthorAsync(change, id, role);
            await CheckAgainAsync(change, output);
            await change.RecordAsync("research.author_joined", Table, id, null, new { lecturerId = scope.UserId, role });
            await change.NotifyAsync("research.author_joined", Table, id, [output.Facts.DeclaredBy]);
            return null;
        }, ct);

    internal Task<Refusal?> LeaveAsync(Guid id, ResearchScope scope, Actor actor, CancellationToken ct) =>
        changes.RunAsync(id, scope, actor, OutputRules.CheckLeave, async (change, output) =>
        {
            await using var command = change.CreateCommand("DELETE FROM research_authors WHERE output_id=@id AND lecturer_id=@person");
            command.Parameters.AddWithValue("id", id);
            command.Parameters.AddWithValue("person", scope.UserId);
            await command.ExecuteNonQueryAsync(ct);
            await CheckAgainAsync(change, output);
            await change.RecordAsync("research.author_left", Table, id, new { lecturerId = scope.UserId }, null);
            await change.NotifyAsync("research.author_left", Table, id, [output.Facts.DeclaredBy]);
            return null;
        }, ct);

    /// <summary>The Secretary has not checked the new list of authors yet, so a verified output waits again.</summary>
    private static async Task CheckAgainAsync(Change change, LockedOutput output)
    {
        if (output.Facts.Status != OutputStatus.Verified) return;
        await using var command = change.CreateCommand(
            $"UPDATE research_outputs SET status='{OutputStatus.Pending}', verified_by=NULL, verified_at=NULL WHERE id=@id");
        command.Parameters.AddWithValue("id", output.Facts.Id);
        await command.ExecuteNonQueryAsync(change.Ct);
        await NotifySecretariesAsync(change, output.Facts.Id);
    }

    private static async Task<Guid?> FindFacultyAsync(Change change)
    {
        await using var command = change.CreateCommand($"SELECT {HomeFaculty.Of("@person")}");
        command.Parameters.AddWithValue("person", change.ActorId);
        return await command.ExecuteScalarAsync(change.Ct) as Guid?;
    }

    /// <summary>Two people who declare in the same year wait for each other, so the same output is never saved twice.</summary>
    private static async Task<Refusal?> CheckContentAsync(Change change, OutputContent content, Guid? exceptId)
    {
        await change.LockTextAsync($"research:{content.AcademicYear}");
        await using var command = change.CreateCommand($"""
            SELECT EXISTS (SELECT 1 FROM semesters WHERE academic_year=@same_year),
                EXISTS (SELECT 1 FROM research_outputs o WHERE {OutputReader.IsSameWork} AND o.id IS DISTINCT FROM @except)
            """);
        OutputReader.AddWork(command, content.AcademicYear, content.Title, content.DoiOrCode);
        Sql.AddId(command, "except", exceptId);
        var (hasYear, exists) = (await Sql.ReadAllAsync(command, reader => (reader.GetBoolean(0), reader.GetBoolean(1)), change.Ct)).Single();
        if (!hasYear) return new(400, "Năm học này chưa có trong dữ liệu của Phòng Đào tạo.");
        return exists ? new(409, "Công trình đã được đồng tác giả kê khai trong năm học này. Hãy liên kết vào công trình đó.") : null;
    }

    private static async Task<Guid> AddOutputAsync(Change change, OutputContent content, Guid fileId)
    {
        await using var command = change.CreateCommand("""
            INSERT INTO research_outputs (declared_by,academic_year,category,title,doi_or_code,issn_isbn,total_authors,evidence_file_id)
            VALUES (@person,@year,@category,@title,@doi,@issn,@total,@file) RETURNING id
            """);
        command.Parameters.AddWithValue("person", change.ActorId);
        command.Parameters.AddWithValue("file", fileId);
        AddContent(command, content);
        return (Guid)(await command.ExecuteScalarAsync(change.Ct))!;
    }

    private static async Task UpdateOutputAsync(Change change, Guid id, OutputContent content, Guid? fileId)
    {
        await using var command = change.CreateCommand($"""
            UPDATE research_outputs SET academic_year=@year, category=@category, title=@title, doi_or_code=@doi, issn_isbn=@issn,
                total_authors=@total, evidence_file_id=coalesce(@file,evidence_file_id), status='{OutputStatus.Pending}', review_note=NULL
            WHERE id=@id
            """);
        command.Parameters.AddWithValue("id", id);
        Sql.AddId(command, "file", fileId);
        AddContent(command, content);
        await command.ExecuteNonQueryAsync(change.Ct);
    }

    private static void AddContent(NpgsqlCommand command, OutputContent content)
    {
        command.Parameters.AddWithValue("year", content.AcademicYear);
        command.Parameters.AddWithValue("category", content.Category);
        command.Parameters.AddWithValue("title", content.Title);
        Sql.AddText(command, "doi", content.DoiOrCode);
        Sql.AddText(command, "issn", content.IssnIsbn);
        command.Parameters.AddWithValue("total", content.TotalAuthors);
    }

    /// <summary>The clock moves inside a transaction, so authors keep the order in which they were linked.</summary>
    private static async Task AddAuthorAsync(Change change, Guid id, string role)
    {
        await using var command = change.CreateCommand(
            "INSERT INTO research_authors (output_id,lecturer_id,author_role,created_at) VALUES (@id,@person,@role,clock_timestamp())");
        command.Parameters.AddWithValue("id", id);
        command.Parameters.AddWithValue("person", change.ActorId);
        command.Parameters.AddWithValue("role", role);
        await command.ExecuteNonQueryAsync(change.Ct);
    }

    private static async Task UpdateRoleAsync(Change change, Guid id, string role)
    {
        await using var command = change.CreateCommand(
            "UPDATE research_authors SET author_role=@role, updated_at = now() WHERE output_id=@id AND lecturer_id=@person");
        command.Parameters.AddWithValue("id", id);
        command.Parameters.AddWithValue("person", change.ActorId);
        command.Parameters.AddWithValue("role", role);
        await command.ExecuteNonQueryAsync(change.Ct);
    }

    private static async Task NotifySecretariesAsync(Change change, Guid id)
    {
        await using var command = change.CreateCommand($"SELECT {ResearchSql.OutputFaculty} FROM research_outputs o WHERE o.id=@id");
        command.Parameters.AddWithValue("id", id);
        if (await command.ExecuteScalarAsync(change.Ct) is Guid faculty)
            await change.NotifyAsync("research.waiting", Table, id, await change.FindPeopleAsync(Change.SecretariesOfFaculty, faculty));
    }
}
