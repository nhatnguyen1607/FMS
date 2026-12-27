using Fms.Files.Interfaces;
using Fms.Research.Models;
using Fms.Shared.Http;
using Fms.Shared.Infrastructure;
using Microsoft.AspNetCore.Http;

namespace Fms.Research.Data;

internal sealed class ConferenceChanges(ProposalChanges changes)
{
    internal const string History = """
        'name',p.name,'heldOn',p.held_on,'place',p.place,'planFile',(SELECT file_name FROM files WHERE id=p.plan_file_id),
        'proceedingsFile',(SELECT file_name FROM files WHERE id=p.proceedings_file_id)
        """;

    internal async Task<ProposalSave> SaveAsync(ProposalRequest request, Guid? id, IFormCollection form, UploadedFile? plan)
    {
        if (id is null && !request.Scope.IsSecretary) return ProposalSave.Deny(Refusal.NotAllowed);
        var wrongDate = new Refusal(400, "Ngày tổ chức phải từ hôm nay trở đi.");
        var name = WorkText.ReadTitle(form["name"]);
        var place = InputText.Trim(form["place"]);
        if (!InputText.HasLength(name, 2, 300)) return ProposalSave.Deny(new(400, "Tên hội thảo cần từ 2 đến 300 ký tự."));
        if (!InputText.HasLength(place, 2, 200)) return ProposalSave.Deny(new(400, "Địa điểm cần từ 2 đến 200 ký tự."));
        if (!QueryValues.TryReadDay(form["heldOn"], out var date) || date is null)
            return ProposalSave.Deny(wrongDate);
        return await changes.RunAsync(request, ProposalSql.Conferences, id, ProposalAction.Edit, VersionCheck.From(form["version"]), plan,
            async (change, today, fileId) =>
            {
                if (date < today) return ProposalSave.Deny(wrongDate);
                await using var command = change.CreateCommand(id is null ? """
                    INSERT INTO conferences (name,place,held_on,plan_file_id,created_by,faculty_id)
                    VALUES (@name,@place,@day,@file,@me,@faculty) RETURNING id
                    """ : """
                    UPDATE conferences SET name=@name,place=@place,held_on=@day,plan_file_id=coalesce(@file,plan_file_id),
                        return_reason=NULL,edited_by=@me,updated_at=clock_timestamp() WHERE id=@id RETURNING id
                    """);
                Sql.AddId(command, "id", id);
                Sql.AddId(command, "file", fileId);
                command.Parameters.AddWithValue("name", name);
                command.Parameters.AddWithValue("place", place);
                command.Parameters.AddWithValue("day", date.Value);
                command.Parameters.AddWithValue("me", change.ActorId);
                command.Parameters.AddWithValue("faculty", request.Scope.FacultyId!.Value);
                return new((Guid)(await command.ExecuteScalarAsync(change.Ct))!, null);
            });
    }

    internal Task<ProposalSave> ProceedingsAsync(ProposalRequest request, Guid id, VersionCheck version, UploadedFile file) =>
        changes.RunAsync(request, ProposalSql.Conferences, id, ProposalAction.Proceedings, version, file, async (change, _, fileId) =>
        {
            await using var command = change.CreateCommand("""
                UPDATE conferences SET proceedings_file_id=@file,updated_at=clock_timestamp() WHERE id=@id
                """);
            command.Parameters.AddWithValue("id", id);
            command.Parameters.AddWithValue("file", fileId!.Value);
            await command.ExecuteNonQueryAsync(change.Ct);
            return new(id, null);
        });
}
