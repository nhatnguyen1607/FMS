using System.Net;
using Fms.Lecturers.Interfaces;
using Fms.Research.Models;
using Microsoft.Extensions.DependencyInjection;
using static Fms.Api.Tests.ResearchScenario;

namespace Fms.Api.Tests;

public sealed class AuthorRequestTests(DatabaseFixture database)
{
    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    [Fact]
    public void The_declarer_decides_requests_independently_of_edit_permission()
    {
        var owner = Guid.NewGuid();
        var faculty = Guid.NewGuid();
        var secretary = new ResearchScope(owner, "Secretary", faculty, null, true, false);
        var output = new OutputFacts(Guid.NewGuid(), OutputStatus.Verified, owner, faculty, 2, [new(owner, Lead)]);
        var actions = OutputActions.For(secretary, output);
        Assert.False(actions.Edit);
        Assert.True(actions.DecideAuthors);
        Assert.False(OutputActions.For(secretary with { UserId = Guid.NewGuid() }, output).DecideAuthors);
    }

    [Fact]
    public async Task Waiting_is_private_and_does_not_change_the_review_or_grant_access()
    {
        var s = await CreateAsync(database);
        var title = s.NewTitle();
        var id = await s.DeclareAsync(title, CoAuthor);
        Assert.Equal(Done, await s.ReviewAsync(s.Secretary, id, "verify"));
        var before = await s.ReadAsync(id);
        Assert.Equal(HttpStatusCode.Forbidden, (await JoinAsync(s.Secretary, id)).Status);
        Assert.Equal(Done, await JoinAsync(s.Colleague, id, Lead));
        Assert.Equal(HttpStatusCode.Conflict, (await JoinAsync(s.Colleague, id, Lead)).Status);
        Assert.Equal(HttpStatusCode.NotFound, await StatusAsync(s.Colleague, $"{OutputsPath}/{id}"));
        Assert.Equal(HttpStatusCode.NotFound, await StatusAsync(s.Colleague, $"{OutputsPath}/{id}/evidence"));
        Assert.Equal(HttpStatusCode.NotFound, await StatusAsync(s.OtherHead, $"{OutputsPath}/{id}"));
        Assert.Equal(0, (await GetAsync(s.Colleague, $"{OutputsPath}?mine=true")).GetProperty("total").GetInt32());
        var after = await s.ReadAsync(id);
        Assert.Equal(before.GetRawText(), after.GetRawText());
        Assert.Empty(after.GetProperty("requests").EnumerateArray());
        Assert.False(after.GetProperty("can").GetProperty("decideAuthors").GetBoolean());
        var detail = await s.ReadAsync(id, s.Author);
        Assert.True(detail.GetProperty("can").GetProperty("decideAuthors").GetBoolean());
        Assert.Single(detail.GetProperty("authors").EnumerateArray());
        var request = Assert.Single(detail.GetProperty("requests").EnumerateArray());
        Assert.Equal(Lead, request.GetProperty("role").GetString());
        Assert.NotNull(request.GetProperty("name").GetString());
        Assert.NotNull(request.GetProperty("departmentName").GetString());
        var waiting = await GetAsync(s.Author, $"{OutputsPath}?waiting=true");
        var item = Assert.Single(waiting.GetProperty("items").EnumerateArray());
        Assert.Equal(id, item.GetProperty("id").GetGuid());
        Assert.True(item.GetProperty("mayDecide").GetBoolean());
        Assert.Equal(request.GetProperty("requestedAt").GetDateTimeOffset(), item.GetProperty("waitingSince").GetDateTimeOffset());

        var matches = $"{OutputsPath}/matches?academicYear=2026&title={Uri.EscapeDataString(title)}";
        var match = Assert.Single((await GetAsync(s.Colleague, matches)).EnumerateArray());
        Assert.True(match.GetProperty("isWaiting").GetBoolean());
        Assert.False(match.GetProperty("isOwn").GetBoolean());
        Assert.False(match.GetProperty("hasLead").GetBoolean());
        Assert.Equal(1, match.GetProperty("linkedAuthors").GetInt32());
        Assert.False((await GetAsync(s.Author, matches))[0].GetProperty("isWaiting").GetBoolean());

        var own = Assert.Single((await GetAsync(s.Colleague, $"{OutputsPath}/requests")).EnumerateArray());
        Assert.Equal(["declaredBy", "id", "requestedAt", "role", "title"], own.EnumerateObject().Select(field => field.Name).Order());
        Assert.Equal(id, own.GetProperty("id").GetGuid());
        Assert.Equal(title, own.GetProperty("title").GetString());
        Assert.Equal(Lead, own.GetProperty("role").GetString());
        Assert.Equal(item.GetProperty("declaredBy").GetProperty("name").GetString(), own.GetProperty("declaredBy").GetString());
        Assert.Equal(request.GetProperty("requestedAt").GetDateTimeOffset(), own.GetProperty("requestedAt").GetDateTimeOffset());
        Assert.Empty((await GetAsync(s.Author, $"{OutputsPath}/requests")).EnumerateArray());
        Assert.Equal(HttpStatusCode.Forbidden, await StatusAsync(database.Admin, $"{OutputsPath}/requests"));
        Assert.Equal(Done, await LeaveAsync(s.Colleague, id));
        Assert.Equal(before.GetRawText(), (await s.ReadAsync(id)).GetRawText());
        Assert.Empty((await GetAsync(s.Colleague, $"{OutputsPath}/requests")).EnumerateArray());
        Assert.Equal(0, (await GetAsync(s.Author, $"{OutputsPath}?waiting=true")).GetProperty("total").GetInt32());
        Assert.Equal(["research.declared", "research.verified", "research.join_requested", "research.join_withdrawn"],
            (await database.ReadHistoryAsync(id)).Select(row => row.Action));
        await CheckNotificationsAsync(id, [("research.join_requested", s.AuthorId)]);
    }

    [Fact]
    public async Task Only_the_declarer_can_decide_even_after_switching_roles()
    {
        var s = await CreateAsync(database);
        var id = await s.DeclareAsync();
        var (person, applicant) = await s.AddPersonAsync("Lecturer");
        Assert.Equal(Done, await JoinAsync(applicant, id));
        var old = await s.ReadVersionAsync(id);
        Assert.Equal(HttpStatusCode.NoContent, await s.EditAsync(id, Declaration(s.NewTitle())));
        foreach (var step in new[] { "confirm", "decline" })
        {
            var route = $"authors/{person}/{step}";
            Assert.Equal(HttpStatusCode.Forbidden, (await s.ReviewAsync(s.Dean, id, route)).Status);
            Assert.Equal(HttpStatusCode.NotFound, (await s.ReviewAsync(applicant, id, route)).Status);
            Assert.Equal(HttpStatusCode.Conflict, await DatabaseFixture.WriteAsync(s.Author, HttpMethod.Post,
                $"{OutputsPath}/{id}/{route}", new { version = old }));
        }
        await LecturerScenario.SwitchAsync(s.Author, await database.AddAssignmentAsync(s.AuthorId, "Secretary", s.Faculty));
        var version = await s.ReadVersionAsync(id);
        Assert.Equal(Done, await s.ReviewAsync(s.Author, id, $"authors/{person}/decline"));
        Assert.Equal(version, await s.ReadVersionAsync(id));
        Assert.Empty((await GetAsync(applicant, $"{OutputsPath}/requests")).EnumerateArray());
        Assert.Equal(HttpStatusCode.NotFound, (await s.ReviewAsync(s.Author, id, $"authors/{person}/confirm")).Status);
        Assert.Equal(Done, await JoinAsync(applicant, id));
        Assert.Equal(Done, await s.ReviewAsync(s.Author, id, $"authors/{person}/confirm"));
        Assert.NotEqual(version, await s.ReadVersionAsync(id));
        Assert.Equal(HttpStatusCode.NotFound, (await s.ReviewAsync(s.Author, id, $"authors/{person}/decline")).Status);
        Assert.Equal(HttpStatusCode.OK, await StatusAsync(applicant, $"{OutputsPath}/{id}/evidence"));
        await CheckNotificationsAsync(id, [("research.join_requested", s.AuthorId), ("research.join_declined", person),
            ("research.join_requested", s.AuthorId), ("research.author_joined", person)]);
    }

    [Fact]
    public async Task Confirmations_follow_decision_order_and_recheck_capacity_and_lead()
    {
        var s = await CreateAsync(database);
        var id = await s.DeclareAsync(role: CoAuthor);
        var (first, one) = await s.AddPersonAsync("Lecturer");
        var (second, two) = await s.AddPersonAsync("Lecturer");
        var (lead, three) = await s.AddPersonAsync("Lecturer");
        var (extra, four) = await s.AddPersonAsync("Lecturer");
        Assert.Equal(Done, await JoinAsync(one, id));
        Assert.Equal(Done, await JoinAsync(two, id, Lead));
        Assert.Equal(Done, await JoinAsync(three, id, Lead));
        Assert.Equal(Done, await JoinAsync(four, id));
        Assert.Equal(Done, await s.ReviewAsync(s.Author, id, $"authors/{second}/confirm"));
        Assert.Equal(HttpStatusCode.Conflict, (await s.ReviewAsync(s.Author, id, $"authors/{lead}/confirm")).Status);
        Assert.Equal(Done, await s.ReviewAsync(s.Author, id, $"authors/{first}/confirm"));
        Assert.Equal(HttpStatusCode.Conflict, (await s.ReviewAsync(s.Author, id, $"authors/{extra}/confirm")).Status);
        Assert.Equal([s.AuthorId, second, first], (await s.ReadAsync(id)).GetProperty("authors").EnumerateArray()
            .Select(row => row.GetProperty("id").GetGuid()));
    }

    [Fact]
    public async Task Approval_ignores_requests_and_prevents_confirmation()
    {
        var s = await CreateAsync(database);
        var id = await s.DeclareAsync();
        var (person, applicant) = await s.AddPersonAsync("Lecturer", faculty: database.OtherFaculty);
        Assert.Equal(Done, await JoinAsync(applicant, id));
        var source = database.Services.GetServices<IWorkloadSource>().Single(item => item.Part == WorkloadPart.Research);
        await using var connection = await database.Source.OpenConnectionAsync(Cancel);
        Assert.Null(await source.DescribeOpenWorkAsync(connection, Guid.NewGuid(), [person], 2026, Cancel));
        Assert.Equal(Done, await s.ReviewAsync(s.Secretary, id, "verify"));
        Assert.Equal(Done, await s.ReviewAsync(s.Dean, id, "approve"));
        Assert.Equal(HttpStatusCode.Conflict, (await s.ReviewAsync(s.Author, id, $"authors/{person}/confirm")).Status);
        var hours = await source.ReadAsync(connection, [person, s.AuthorId], 2026, Cancel);
        Assert.Equal(s.AuthorId, Assert.Single(hours).LecturerId);
        Assert.Equal(Done, await LeaveAsync(applicant, id));
    }

    [Fact]
    public async Task Closing_blocks_join_confirmation_and_leaving_but_not_withdrawal()
    {
        var s = await CreateAsync(database);
        var id = await s.DeclareAsync();
        Assert.Equal(Done, await JoinAsync(s.Colleague, id));
        await s.ConfirmOnlyRequestAsync(id);
        var (person, applicant) = await s.AddPersonAsync("Lecturer");
        Assert.Equal(Done, await JoinAsync(applicant, id));
        await using var command = database.Source.CreateCommand("""
            INSERT INTO lecturer_workloads (user_id,academic_year,faculty_id,teaching_quota,research_quota,reduction_hours,
                teaching_hours,thesis_hours,research_hours,overtime_hours,approved_by,approved_at)
            VALUES (@user,2026,@faculty,1,1,0,0,0,0,0,@user,now())
            """);
        command.Parameters.AddWithValue("user", s.AuthorId);
        command.Parameters.AddWithValue("faculty", s.Faculty);
        await command.ExecuteNonQueryAsync(Cancel);
        Assert.Equal(HttpStatusCode.Conflict, (await LeaveAsync(s.Colleague, id)).Status);
        Assert.Equal(HttpStatusCode.Conflict, (await JoinAsync(s.Head, id)).Status);
        Assert.Equal(HttpStatusCode.Conflict, (await s.ReviewAsync(s.Author, id, $"authors/{person}/confirm")).Status);
        Assert.Equal(Done, await LeaveAsync(applicant, id));
    }

    private async Task CheckNotificationsAsync(Guid id, (string Kind, Guid Person)[] expected)
    {
        await using var command = database.Source.CreateCommand("""
            SELECT kind,user_id FROM notifications WHERE record_id=@id AND kind IN
                ('research.join_requested','research.join_declined','research.author_joined','research.join_withdrawn') ORDER BY created_at
            """);
        command.Parameters.AddWithValue("id", id);
        await using var reader = await command.ExecuteReaderAsync(Cancel);
        var found = new List<(string, Guid)>();
        while (await reader.ReadAsync(Cancel)) found.Add((reader.GetString(0), reader.GetGuid(1)));
        Assert.Equal(expected, found);
    }
}
