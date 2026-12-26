using System.Net;
using Fms.Testing;
using static Fms.Api.Tests.ThesisScenario;

namespace Fms.Api.Tests;

public sealed class ThesisCouncilTests(DatabaseFixture database)
{
    [Fact]
    public async Task The_reviewer_is_never_the_supervisor()
    {
        var scenario = await CreateAsync(database);
        var thesis = await scenario.RegisterAsync();
        Assert.Equal(HttpStatusCode.BadRequest, (await scenario.ChooseReviewerAsync(thesis, scenario.SupervisorId)).Status);
        Assert.Equal(Done, await scenario.ChooseReviewerAsync(thesis, scenario.ReviewerId));
        var swap = new { titleVi = "A", titleEn = "B", supervisorId = scenario.ReviewerId, version = await scenario.ReadVersionAsync(thesis) };
        Assert.Equal(HttpStatusCode.BadRequest, (await WriteAsync(scenario.Head, HttpMethod.Put, $"{ThesesPath}/{thesis}", swap)).Status);
    }

    [Fact]
    public async Task A_council_needs_a_secretary_a_thesis_and_reviewers_before_it_is_submitted()
    {
        var scenario = await CreateAsync(database);
        var empty = await scenario.CreateCouncilAsync();
        Assert.Contains("chưa có khóa luận", (await scenario.MoveAsync(scenario.Head, empty, "submit")).Detail);

        var thesis = await scenario.PrepareAsync();
        var council = await scenario.CreateCouncilAsync(thesis);
        var withoutSecretary = scenario.Council([thesis], await scenario.ReadCouncilVersionAsync(council), withSecretary: false);
        Assert.Equal(Done, await WriteAsync(scenario.Head, HttpMethod.Put, $"{CouncilsPath}/{council}", withoutSecretary));
        Assert.Contains("thư ký", (await scenario.MoveAsync(scenario.Head, council, "submit")).Detail);
    }

    [Fact]
    public async Task A_council_without_a_date_a_room_or_a_chair_is_not_submitted_or_approved()
    {
        var scenario = await CreateAsync(database);
        var thesis = await scenario.PrepareAsync();
        var council = await scenario.CreateCouncilAsync(thesis);
        var secretary = new { lecturerId = scenario.SecretaryOfCouncilId, role = "SECRETARY" };
        var chair = new { lecturerId = scenario.ReviewerId, role = "CHAIR" };
        async Task<string?> SubmitAsync(string? defendsAt, string? room, params object[] members)
        {
            var body = new { name = "Hội đồng", defendsAt, room, members, thesisIds = new[] { thesis }, version = await scenario.ReadCouncilVersionAsync(council) };
            Assert.Equal(Done, await WriteAsync(scenario.Head, HttpMethod.Put, $"{CouncilsPath}/{council}", body));
            return (await scenario.MoveAsync(scenario.Head, council, "submit")).Detail;
        }

        Assert.Contains("thời gian và phòng", await SubmitAsync(null, "A101", chair, secretary));
        Assert.Contains("thời gian và phòng", await SubmitAsync("2099-05-01T08:00:00+07:00", null, chair, secretary));
        Assert.Contains("chủ tịch", await SubmitAsync("2099-05-01T08:00:00+07:00", "A101", secretary));
        Assert.Null(await SubmitAsync("2099-05-01T08:00:00+07:00", "A101", chair, secretary));

        await database.ReadAsync<Guid>("UPDATE thesis_councils SET room=NULL WHERE id=@id RETURNING id", council);
        Assert.Contains("thời gian và phòng", (await scenario.MoveAsync(scenario.Dean, council, "approve")).Detail);
    }

    [Fact]
    public async Task The_secretary_never_supervises_a_thesis_of_the_council()
    {
        var scenario = await CreateAsync(database);
        var thesis = await scenario.PrepareAsync();
        var council = await scenario.CreateCouncilAsync(thesis);
        async Task<(HttpStatusCode Status, string? Detail)> ChangeSupervisorAsync() => await WriteAsync(scenario.Head, HttpMethod.Put, $"{ThesesPath}/{thesis}",
            new { titleVi = "A", titleEn = "B", supervisorId = scenario.SecretaryOfCouncilId, version = await scenario.ReadVersionAsync(thesis) });
        Assert.Equal(HttpStatusCode.Conflict, (await ChangeSupervisorAsync()).Status);

        const string swap = "UPDATE theses SET supervisor_id=(SELECT lecturer_id FROM thesis_council_members WHERE council_id=theses.council_id AND role='SECRETARY') WHERE id=@id RETURNING id";
        await database.ReadAsync<Guid>(swap, thesis);
        Assert.Contains("Thư ký hội đồng", (await scenario.MoveAsync(scenario.Head, council, "submit")).Detail);

        await database.ReadAsync<Guid>(
            "UPDATE thesis_councils SET status='DEAN_APPROVED',reviewed_at=now(),reviewed_by=(SELECT supervisor_id FROM theses WHERE council_id=@id) WHERE id=@id RETURNING id", council);
        Assert.Equal(HttpStatusCode.Conflict, (await scenario.SaveScoresAsync(thesis)).Status);
        Assert.False((await scenario.ReadAsync(thesis, scenario.SecretaryOfCouncil)).GetProperty("can").GetProperty("enterScores").GetBoolean());
    }

    [Fact]
    public async Task Scores_wait_for_the_approval_and_are_kept_in_the_history()
    {
        var scenario = await CreateAsync(database);
        var thesis = await scenario.PrepareAsync();
        var council = await scenario.CreateCouncilAsync(thesis);
        Assert.Equal(HttpStatusCode.Conflict, (await scenario.SaveScoresAsync(thesis)).Status);
        Assert.Equal(Done, await scenario.MoveAsync(scenario.Head, council, "submit"));
        Assert.Equal(HttpStatusCode.Conflict, (await scenario.SaveScoresAsync(thesis)).Status);
        Assert.Equal(Done, await scenario.MoveAsync(scenario.Dean, council, "approve"));

        foreach (var browser in new[] { scenario.Supervisor, scenario.Reviewer, scenario.Secretary, scenario.Head })
            Assert.Equal(HttpStatusCode.Forbidden, (await scenario.SaveScoresAsync(thesis, browser: browser)).Status);
        Assert.Equal(HttpStatusCode.BadRequest, (await scenario.SaveScoresAsync(thesis, 10.5m)).Status);
        Assert.Equal(Done, await scenario.SaveScoresAsync(thesis, 8));
        Assert.Equal(Done, await scenario.SaveScoresAsync(thesis, 9));

        var detail = await scenario.ReadAsync(thesis);
        Assert.Equal((5, "IN_PROGRESS"), (CurrentStep(detail), detail.GetProperty("thesis").GetProperty("status").GetString()));
        Assert.Equal(System.Text.Json.JsonValueKind.Null, detail.GetProperty("scores").GetProperty("final").ValueKind);
        var last = (await database.ReadHistoryAsync(thesis)).Last();
        Assert.Equal(("thesis.scored", scenario.SecretaryOfCouncilId), (last.Action, last.UserId!.Value));
        Assert.Equal((8m, 9m), (last.Old!.Value.GetProperty("council").GetDecimal(), last.New!.Value.GetProperty("council").GetDecimal()));
        Assert.Equal(ApiFactory.CallerAddress, last.Address);
    }

    [Fact]
    public async Task The_dean_rejects_and_reopens_with_a_reason_until_scores_exist()
    {
        var scenario = await CreateAsync(database);
        var thesis = await scenario.PrepareAsync();
        var council = await scenario.CreateCouncilAsync(thesis);
        Assert.Equal(Done, await scenario.MoveAsync(scenario.Head, council, "submit"));
        Assert.Equal(HttpStatusCode.Conflict, (await EditAsync(scenario, council, thesis)).Status);
        Assert.Equal(HttpStatusCode.BadRequest, (await scenario.MoveAsync(scenario.Dean, council, "reject")).Status);
        Assert.Equal(Done, await scenario.MoveAsync(scenario.Dean, council, "reject", "Thiếu chủ tịch"));
        Assert.Equal(Done, await EditAsync(scenario, council, thesis));
        Assert.Equal(Done, await scenario.MoveAsync(scenario.Head, council, "submit"));
        Assert.Equal(Done, await scenario.MoveAsync(scenario.Dean, council, "approve"));

        Assert.Equal(HttpStatusCode.BadRequest, (await scenario.MoveAsync(scenario.Dean, council, "reopen")).Status);
        Assert.Equal(Done, await scenario.MoveAsync(scenario.Dean, council, "reopen", "Đổi phòng"));
        Assert.Equal(HttpStatusCode.Conflict, (await scenario.SaveScoresAsync(thesis)).Status);
        Assert.Equal(Done, await scenario.MoveAsync(scenario.Head, council, "submit"));
        Assert.Equal(Done, await scenario.MoveAsync(scenario.Dean, council, "approve"));
        Assert.Equal(Done, await scenario.SaveScoresAsync(thesis));
        Assert.Equal(HttpStatusCode.Conflict, (await scenario.MoveAsync(scenario.Dean, council, "reopen", "Đổi phòng")).Status);
    }

    [Fact]
    public async Task A_thesis_sits_in_one_council_and_its_rate_is_then_fixed()
    {
        var scenario = await CreateAsync(database);
        var thesis = await scenario.PrepareAsync();
        var council = await scenario.CreateCouncilAsync(thesis);
        Assert.Equal(HttpStatusCode.Conflict,
            (await WriteAsync(scenario.Head, HttpMethod.Post, CouncilsPath, scenario.Council([thesis]))).Status);
        Assert.Equal(HttpStatusCode.Conflict, (await scenario.SaveRateAsync(thesis, 50)).Status);
        Assert.Empty((await GetAsync(scenario.Head, $"{CouncilsPath}/candidates?semesterId={scenario.Semester}")).EnumerateArray());

        Assert.Equal(Done, await EditAsync(scenario, council));
        Assert.Equal(Done, await scenario.SaveRateAsync(thesis, 50));
    }

    [Fact]
    public async Task One_of_two_decisions_at_once_wins()
    {
        var scenario = await CreateAsync(database);
        var council = await scenario.CreateCouncilAsync(await scenario.PrepareAsync());
        Assert.Equal(Done, await scenario.MoveAsync(scenario.Head, council, "submit"));
        var results = await Task.WhenAll(scenario.MoveAsync(scenario.Dean, council, "approve"),
            scenario.MoveAsync(scenario.Dean, council, "reject", "Thiếu chủ tịch"));
        Assert.Equal([HttpStatusCode.NoContent, HttpStatusCode.Conflict], results.Select(result => result.Status).Order());
    }

    [Fact]
    public async Task Wrong_members_and_names_are_refused()
    {
        var scenario = await CreateAsync(database);
        object Body(string name, params object[] members) => new { semesterId = scenario.Semester, name, members };
        async Task<HttpStatusCode> TryAsync(object body) => (await WriteAsync(scenario.Head, HttpMethod.Post, CouncilsPath, body)).Status;
        var first = new { lecturerId = scenario.SupervisorId, role = "CHAIR" };

        Assert.Equal(HttpStatusCode.OK, await TryAsync(Body("Hội đồng 1", first)));
        Assert.Equal(HttpStatusCode.Conflict, await TryAsync(Body("hội đồng 1", first)));
        Assert.Equal(HttpStatusCode.BadRequest, await TryAsync(Body("Hội đồng 2", first, first)));
        Assert.Equal(HttpStatusCode.BadRequest, await TryAsync(Body("Hội đồng 2", first, new { lecturerId = scenario.ReviewerId, role = "CHAIR" })));
        Assert.Equal(HttpStatusCode.BadRequest, await TryAsync(Body("Hội đồng 2", new { lecturerId = database.UserFor("Lecturer"), role = "MEMBER" })));
        Assert.Equal(HttpStatusCode.BadRequest, await TryAsync(Body("Hội đồng 2", new { lecturerId = scenario.ReviewerId, role = "BOSS" })));
    }

    private static async Task<(HttpStatusCode Status, string? Detail)> EditAsync(ThesisScenario scenario, Guid council, params Guid[] theses) =>
        await WriteAsync(scenario.Head, HttpMethod.Put, $"{CouncilsPath}/{council}",
            scenario.Council(theses, await scenario.ReadCouncilVersionAsync(council)));
}
