using System.Net;
using System.Text.Json;
using Fms.Shared.Http;
using Fms.Shared.Infrastructure;
using static Fms.Api.Tests.LabScenario;
using static Fms.Api.Tests.StudentProjectScenario;
using static System.Net.HttpStatusCode;

namespace Fms.Api.Tests;

public sealed class StudentProjectReviewTests(DatabaseFixture database)
{
    [Fact]
    public async Task Return_restarts_review_and_only_one_concurrent_approval_wins()
    {
        using var s = await StartAsync(database);
        var name = $"Dự án {Guid.NewGuid():N}";
        var path = await s.RegisterAsync(name);
        var first = await s.Version(path);
        var detail = await GetAsync(s.Vice, path);
        Assert.True(detail.GetProperty("actions").GetProperty("canEndorse").GetBoolean());
        Assert.True(detail.GetProperty("mayDecide").GetBoolean());
        Assert.Equal(Conflict, (await s.Decide(s.Dean, path, "approve")).Status);
        Assert.Equal(Conflict, (await s.Decide(s.Dean, path, "return")).Status);
        Assert.Equal(Conflict, (await s.Upload(s.Teacher, path, "report")).Status);
        foreach (var reason in new[] { " a ", new string('a', 501) })
            Refused(await s.Decide(s.Vice, path, "return", reason: reason), BadRequest, ReasonInput.Problem);
        Assert.Equal(Done, (await s.Decide(s.Vice, path, "endorse")).Status);
        Refused(await SendAsync(s.Teacher, HttpMethod.Put, path, s.Draft(name, version: await s.Version(path))), Conflict, PastReview);
        Refused(await s.Decide(s.Vice, path, "endorse", first), Conflict, Refusal.Outdated.Message);
        Assert.Equal(Done, (await s.Decide(s.Dean, path, "return")).Status);
        detail = await GetAsync(s.Teacher, path);
        Assert.Equal("RETURNED", detail.GetProperty("state").GetString());
        Assert.Equal("Bổ sung", detail.GetProperty("returnReason").GetString());
        Assert.Equal(JsonValueKind.Null, detail.GetProperty("endorsedBy").ValueKind);
        Assert.Equal(Done, (await SendAsync(s.Teacher, HttpMethod.Put, path, s.Draft(name, version: await s.Version(path)))).Status);
        Assert.Equal("ENDORSING", (await GetAsync(s.Teacher, path)).GetProperty("state").GetString());
        Assert.Equal(Done, (await s.Decide(s.Vice, path, "endorse")).Status);
        var version = await s.Version(path);
        var attempts = await Task.WhenAll(s.Decide(s.Dean, path, "approve", version), s.Decide(s.Dean, path, "approve", version));
        Assert.Equal([Done, Conflict], attempts.Select(attempt => attempt.Status).Order());
        Assert.Equal(Conflict, (await s.Upload(s.Secretary, path, "result")).Status);
        Assert.Equal(BadRequest, (await s.Upload(s.Teacher, path, "report", file: [1])).Status);
        Assert.Equal(Done, (await s.Upload(s.Teacher, path, "report")).Status);
        Assert.Equal(Done, (await s.Upload(s.Teacher, path, "report", file: ThesisScenario.Pdf("replacement"))).Status);
        Assert.True((await GetAsync(s.Secretary, path)).GetProperty("actions").GetProperty("canRecordResult").GetBoolean());
        Assert.Equal(BadRequest, (await s.Upload(s.Secretary, path, "result", file: [2])).Status);
        Assert.Equal(BadRequest, (await s.Upload(s.Secretary, path, "result", "OTHER")).Status);
        Assert.Equal(BadRequest, (await FormAsync(s.Secretary, path + "/result", new() { ["version"] = await s.Version(path) }, Pdf)).Status);
        Assert.Equal(Done, (await s.Upload(s.Secretary, path, "result", "FAILED")).Status);
        Assert.Equal(Conflict, (await s.Upload(s.Secretary, path, "result")).Status);
        Assert.Equal(Conflict, (await s.Upload(s.Teacher, path, "report")).Status);
        Assert.Equal("FAILED", (await GetAsync(s.Head, path)).GetProperty("state").GetString());
        Assert.Equal(1, (await GetAsync(s.Secretary, Projects + "?state=FINISHED")).GetProperty("counts").GetProperty("finished").GetInt32());
        await s.CheckLogAsync(path, name, ["created", "endorsed", "returned", "edited", "endorsed", "approved", "submitted", "submitted", "finished"],
            ("waiting", s.ViceId), ("waiting", s.DeanId), ("returned", s.TeacherId), ("waiting", s.ViceId), ("waiting", s.DeanId),
            ("approved", s.TeacherId), ("submitted", s.SecretaryId), ("submitted", s.SecretaryId), ("finished", s.TeacherId));
        foreach (var actor in new[] { s.Teacher, s.Dean, s.Head, s.Secretary, s.Vice, s.OtherHead, s.Training, database.Dean })
        {
            var visible = actor != s.OtherHead && actor != s.Training && actor != database.Dean;
            foreach (var file in new[] { "/report", "/minutes" })
                Assert.Equal(visible ? OK : NotFound, await StatusAsync(actor, path + file));
        }
        foreach (var file in new[] { "/report", "/minutes" }) Assert.Equal(Forbidden, await StatusAsync(database.Admin, path + file));
        Assert.Equal(ThesisScenario.Pdf("replacement"), await s.Teacher.GetByteArrayAsync(path + "/report", Cancel));
    }

    [Fact]
    public async Task The_only_vice_dean_supervises_and_cannot_review_or_record_their_own_project()
    {
        using var s = await StartAsync(database);
        var path = await s.RegisterAsync(teacher: s.Vice);
        Assert.Equal("APPROVING", (await GetAsync(s.Vice, path)).GetProperty("state").GetString());
        Refused(await s.Decide(s.Vice, path, "endorse"), Forbidden, Own);
        Refused(await s.Decide(s.Vice, path, "return"), Forbidden, Own);
        var message = Assert.Single((await GetAsync(s.Dean, "/api/v1/notifications")).GetProperty("items").EnumerateArray());
        Assert.Equal(Key(path), message.GetProperty("openId").GetGuid());
        Assert.Empty((await GetAsync(s.Vice, "/api/v1/notifications")).GetProperty("items").EnumerateArray());
        Assert.Equal(Done, (await s.Decide(s.Dean, path, "approve")).Status);
        var approved = await GetAsync(s.Vice, path);
        Assert.Equal(JsonValueKind.Null, approved.GetProperty("endorsedBy").ValueKind);
        Assert.Equal(JsonValueKind.Null, approved.GetProperty("endorsedAt").ValueKind);
        Assert.Equal(Done, (await s.Upload(s.Vice, path, "report")).Status);
        await LecturerScenario.SwitchAsync(s.Vice, await database.AddAssignmentAsync(s.ViceId, "Secretary", s.Faculty));
        Refused(await s.Upload(s.Vice, path, "result"), Forbidden, Own);
        Assert.Equal(Done, (await s.Upload(s.Secretary, path, "result")).Status);
        Assert.Equal("PASSED", (await GetAsync(s.Dean, path)).GetProperty("state").GetString());
        var own = await s.RegisterAsync("Tự duyệt", s.Training);
        await LecturerScenario.SwitchAsync(s.Training, await database.AddAssignmentAsync(
            await database.ReadAsync<Guid>("SELECT supervisor_id FROM student_projects WHERE id=@id", Key(own)), "Dean", s.Faculty));
        Refused(await s.Decide(s.Training, own, "approve"), Forbidden, Own);
    }

    [Fact]
    public async Task Losing_the_reviewer_moves_a_pending_project_to_the_dean()
    {
        using var s = await StartAsync(database);
        var path = await s.RegisterAsync();
        Assert.Equal(Done, (await s.Decide(s.Vice, path, "return")).Status);
        Assert.Equal(Done, (await SendAsync(s.Teacher, HttpMethod.Put, path, s.Draft(version: await s.Version(path)))).Status);
        await database.ReadAsync<Guid>("UPDATE users SET status='BLOCKED' WHERE id=@id RETURNING id", s.ViceId);
        Assert.Equal(Done, (await s.Decide(s.Dean, path, "approve")).Status);
        Assert.True(await database.ReadAsync<bool>("SELECT endorsed_by=approved_by AND endorsed_at=approved_at FROM student_projects WHERE id=@id", Key(path)));
    }
}
