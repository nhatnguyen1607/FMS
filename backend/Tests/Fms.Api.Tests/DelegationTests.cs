using System.Net;
using System.Text.Json;
using static Fms.Api.Tests.EOfficeScenario;

namespace Fms.Api.Tests;

public sealed class DelegationTests(DatabaseFixture database)
{
    [Fact]
    public async Task Only_the_faculty_dean_can_create_and_end_a_delegation_and_overlap_is_a_conflict()
    {
        using var scenario = await CreateAsync(database);
        var today = await scenario.TodayAsync();
        var tomorrow = today.AddDays(1);
        var input = new { viceDeanId = scenario.ViceId, startsOn = Date(today), endsOn = Date(tomorrow) };
        foreach (var browser in new[] { scenario.Admin, scenario.Author, scenario.Head, scenario.Secretary, scenario.Vice })
        {
            Assert.Equal(HttpStatusCode.Forbidden, await StatusAsync(browser, Delegations));
            Assert.Equal(HttpStatusCode.Forbidden, (await WriteAsync(browser, Delegations, input)).Status);
            Assert.Equal(HttpStatusCode.Forbidden, (await WriteAsync(browser, $"{Delegations}/{Guid.NewGuid()}/end")).Status);
        }
        Assert.Equal(HttpStatusCode.BadRequest, (await WriteAsync(scenario.ForeignDean, Delegations, input)).Status);
        Assert.Equal(HttpStatusCode.BadRequest, (await WriteAsync(scenario.Dean, Delegations,
            new { input.viceDeanId, startsOn = Date(today.AddDays(-1)), input.endsOn })).Status);
        Assert.Equal(HttpStatusCode.BadRequest, (await WriteAsync(scenario.Dean, Delegations,
            new { input.viceDeanId, startsOn = Date(tomorrow), endsOn = Date(today) })).Status);

        var results = await Task.WhenAll(WriteAsync(scenario.Dean, Delegations, input), WriteAsync(scenario.Dean, Delegations, input));
        Assert.Equal(new[] { HttpStatusCode.OK, HttpStatusCode.Conflict }, results.Select(result => result.Status).Order());
        var list = await GetAsync(scenario.Dean, Delegations);
        var item = Assert.Single(list.GetProperty("items").EnumerateArray());
        Assert.Equal("ACTIVE", item.GetProperty("state").GetString());
        Assert.Equal(scenario.ViceId, Assert.Single(list.GetProperty("candidates").EnumerateArray()).GetProperty("id").GetGuid());
        var id = item.GetProperty("id").GetGuid();
        Assert.Equal(HttpStatusCode.NotFound, (await WriteAsync(scenario.ForeignDean, $"{Delegations}/{id}/end")).Status);
        Assert.Equal(Done, (await WriteAsync(scenario.Dean, $"{Delegations}/{id}/end")).Status);
        Assert.Equal(HttpStatusCode.Conflict, (await WriteAsync(scenario.Dean, $"{Delegations}/{id}/end")).Status);
        Assert.Equal(["delegation.created", "delegation.ended"], (await database.ReadHistoryAsync(id)).Select(row => row.Action));
        Assert.Equal(new[] { "delegation.created", "delegation.ended" }.Order(),
            (await RequestWorkflowTests.KindsAsync(scenario.Vice, id)).Order());
        Assert.Equal(HttpStatusCode.OK, (await WriteAsync(scenario.Dean, Delegations,
            new { input.viceDeanId, startsOn = Date(tomorrow), endsOn = Date(tomorrow) })).Status);
        Assert.Equal(JsonValueKind.Null, (await GetAsync(scenario.Vice, Requests)).GetProperty("delegation").ValueKind);
        var upcoming = (await GetAsync(scenario.Dean, Delegations)).GetProperty("items")[0];
        Assert.Equal("UPCOMING", upcoming.GetProperty("state").GetString());
        Assert.Equal(Done, (await WriteAsync(scenario.Dean, $"{Delegations}/{upcoming.GetProperty("id").GetGuid()}/end")).Status);
    }

    [Fact]
    public async Task A_decision_waits_for_a_delegation_that_is_being_ended()
    {
        using var scenario = await CreateAsync(database);
        var today = Date(await scenario.TodayAsync());
        Assert.Equal(HttpStatusCode.OK, (await WriteAsync(scenario.Dean, Delegations,
            new { viceDeanId = scenario.ViceId, startsOn = today, endsOn = today })).Status);
        var id = await scenario.CreateRequestAsync(Form(submit: true));
        Assert.Equal(Done, (await scenario.MoveAsync(scenario.Head, id, "approve")).Status);
        var version = await scenario.VersionAsync(id);

        await using var connection = await database.Source.OpenConnectionAsync(Cancel);
        await using var ending = await connection.BeginTransactionAsync(Cancel);
        await using var end = connection.CreateCommand();
        end.CommandText = "UPDATE delegations SET ended_at=clock_timestamp() WHERE vice_dean_id=@vice";
        end.Parameters.AddWithValue("vice", scenario.ViceId);
        await end.ExecuteNonQueryAsync(Cancel);
        var decision = scenario.MoveAsync(scenario.Vice, id, "approve", version: version);
        await Task.WhenAny(decision, Task.Delay(TimeSpan.FromSeconds(1), Cancel));
        Assert.False(decision.IsCompleted);
        await ending.CommitAsync(Cancel);
        Assert.Equal(HttpStatusCode.NotFound, (await decision).Status);
        Assert.Equal("PENDING", (await scenario.ReadAsync(id)).GetProperty("status").GetString());
    }

    [Fact]
    public async Task A_delegation_ends_when_the_dean_who_gave_it_loses_that_role()
    {
        using var scenario = await CreateAsync(database);
        await scenario.AddPersonAsync("Dean");
        var today = await scenario.TodayAsync();
        foreach (var day in new[] { today, today.AddDays(1) })
            Assert.Equal(HttpStatusCode.OK, (await WriteAsync(scenario.Dean, Delegations,
                new { viceDeanId = scenario.ViceId, startsOn = Date(day), endsOn = Date(day) })).Status);
        var ids = (await GetAsync(scenario.Dean, Delegations)).GetProperty("items").EnumerateArray()
            .Select(item => item.GetProperty("id").GetGuid()).ToArray();
        var request = await scenario.CreateRequestAsync(Form(submit: true));
        Assert.Equal(Done, (await scenario.MoveAsync(scenario.Head, request, "approve")).Status);
        Assert.Equal(HttpStatusCode.OK, await StatusAsync(scenario.Vice, $"{Requests}/{request}"));

        var headRole = await RoleAsync(scenario.HeadId, "DepartmentHead");
        await database.AddAssignmentAsync(scenario.DeanId, "Lecturer", scenario.Faculty);
        var foreignRole = await database.AddAssignmentAsync(scenario.DeanId, "Dean", database.OtherFaculty);
        foreach (var other in new[] { headRole, foreignRole }) await RevokeAsync(scenario, other);
        Assert.Equal(HttpStatusCode.OK, await StatusAsync(scenario.Vice, $"{Requests}/{request}"));

        await RevokeAsync(scenario, await RoleAsync(scenario.DeanId, "Dean"));
        Assert.Equal(HttpStatusCode.NotFound, await StatusAsync(scenario.Vice, $"{Requests}/{request}"));
        Assert.Equal(HttpStatusCode.NotFound, (await scenario.MoveAsync(scenario.Vice, request, "approve")).Status);
        foreach (var id in ids)
        {
            Assert.Equal(["delegation.created", "delegation.ended"], (await database.ReadHistoryAsync(id)).Select(row => row.Action));
            Assert.Contains("delegation.ended", await RequestWorkflowTests.KindsAsync(scenario.Vice, id));
            Assert.Contains("delegation.ended", await RequestWorkflowTests.KindsAsync(scenario.Dean, id));
        }
    }

    [Fact]
    public async Task A_dean_who_is_losing_the_role_cannot_leave_a_new_delegation_behind()
    {
        using var scenario = await CreateAsync(database);
        var today = Date(await scenario.TodayAsync());
        await using var connection = await database.Source.OpenConnectionAsync(Cancel);
        await using var revoking = await connection.BeginTransactionAsync(Cancel);
        await using var revoke = connection.CreateCommand();
        revoke.CommandText = "DELETE FROM assignments WHERE user_id=@dean AND role='Dean'";
        revoke.Parameters.AddWithValue("dean", scenario.DeanId);
        await revoke.ExecuteNonQueryAsync(Cancel);
        var creating = WriteAsync(scenario.Dean, Delegations, new { viceDeanId = scenario.ViceId, startsOn = today, endsOn = today });
        await Task.WhenAny(creating, Task.Delay(TimeSpan.FromSeconds(1), Cancel));
        await revoking.CommitAsync(Cancel);
        Assert.Equal(HttpStatusCode.Forbidden, (await creating).Status);
    }

    private Task<Guid> RoleAsync(Guid person, string role) =>
        database.ReadAsync<Guid>($"SELECT id FROM assignments WHERE user_id=@id AND role='{role}'", person);

    private static async Task RevokeAsync(EOfficeScenario scenario, Guid assignment) =>
        Assert.Equal(Done, await DatabaseFixture.WriteAsync(scenario.Admin, HttpMethod.Delete, $"/api/v1/assignments/{assignment}"));

    [Fact]
    public async Task Only_todays_valid_delegation_confers_access_and_decisions_keep_their_origin()
    {
        using var scenario = await CreateAsync(database);
        var id = await scenario.CreateRequestAsync(Form(submit: true));
        Assert.Equal(Done, (await scenario.MoveAsync(scenario.Head, id, "approve")).Status);
        var today = await scenario.TodayAsync();
        await using var expired = database.Source.CreateCommand("""
            INSERT INTO delegations (faculty_id,vice_dean_id,starts_on,ends_on,delegated_by)
            VALUES (@faculty,@vice,@yesterday,@yesterday,@dean)
            """);
        expired.Parameters.AddWithValue("faculty", scenario.Faculty);
        expired.Parameters.AddWithValue("vice", scenario.ViceId);
        expired.Parameters.AddWithValue("dean", scenario.DeanId);
        expired.Parameters.AddWithValue("yesterday", today.AddDays(-1));
        await expired.ExecuteNonQueryAsync(Cancel);
        Assert.Equal(HttpStatusCode.NotFound, await StatusAsync(scenario.Vice, $"{Requests}/{id}"));
        Assert.Equal(HttpStatusCode.OK, (await WriteAsync(scenario.Dean, Delegations,
            new { viceDeanId = scenario.ViceId, startsOn = Date(today), endsOn = Date(today) })).Status);
        Assert.Equal(HttpStatusCode.OK, await StatusAsync(scenario.Vice, $"{Requests}/departments"));
        Assert.True((await scenario.ReadAsync(id, scenario.Dean)).GetProperty("actions").GetProperty("canDecide").GetBoolean());
        Assert.Equal(Done, (await scenario.MoveAsync(scenario.Vice, id, "approve")).Status);
        Assert.True((await scenario.ReadAsync(id)).GetProperty("steps")[1].GetProperty("byDelegation").GetBoolean());

        await using var revoke = database.Source.CreateCommand("DELETE FROM assignments WHERE user_id=@vice AND role='ViceDean'");
        revoke.Parameters.AddWithValue("vice", scenario.ViceId);
        await database.AddAssignmentAsync(scenario.ViceId, "Lecturer", scenario.Faculty);
        await revoke.ExecuteNonQueryAsync(Cancel);
        Assert.Equal(HttpStatusCode.NotFound, await StatusAsync(scenario.Vice, $"{Requests}/{id}"));
        Assert.True((await scenario.ReadAsync(id)).GetProperty("steps")[1].GetProperty("byDelegation").GetBoolean());
    }
}
