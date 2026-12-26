using System.Net;
using System.Text.Json;
using static Fms.Api.Tests.ResearchScenario;

namespace Fms.Api.Tests;

public sealed class SubmissionListTests(DatabaseFixture database)
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task The_last_submission_sets_the_age_and_the_oldest_comes_first(bool plans)
    {
        var s = await WorkloadScenario.CreateAsync(database);
        var path = plans ? TeachingScenario.PlansPath : ThesisScenario.CouncilsPath;
        var table = plans ? "teaching_plans" : "thesis_councils";
        var action = plans ? "teaching_plan.submitted" : "thesis_council.submitted";
        var first = await InsertAsync("20201", 90);
        var second = await InsertAsync("20202", 60);
        var recent = await InsertAsync("20261", 100);
        await SubmitAsync(recent, 1);

        JsonElement Header(JsonElement item) => plans ? item.GetProperty("plan") : item;
        Guid Id(JsonElement item) => Header(item).GetProperty("id").GetGuid();
        var all = await GetAsync(s.Dean, path);
        Assert.Equal([recent, second, first], all.GetProperty("items").EnumerateArray().Select(Id));
        var proposed = await GetAsync(s.Dean, path + "?status=DEPT_PROPOSED");
        Assert.Equal([first, second, recent], proposed.GetProperty("items").EnumerateArray().Select(Id));
        Assert.False(Header(proposed.GetProperty("items")[2]).GetProperty("overdue").GetBoolean());
        var overdue = await GetAsync(s.Dean, path + "?overdue=true");
        Assert.Equal(2, overdue.GetProperty("total").GetInt32());
        Assert.Equal([first, second], overdue.GetProperty("items").EnumerateArray().Select(Id));
        foreach (var item in overdue.GetProperty("items").EnumerateArray())
        {
            Assert.True(Header(item).GetProperty("overdue").GetBoolean());
            Assert.Equal(JsonValueKind.String, Header(item).GetProperty("submittedAt").ValueKind);
        }
        Assert.Equal(0, (await GetAsync(database.Dean, path + "?overdue=true&facultyId=" + s.Faculty)).GetProperty("total").GetInt32());
        Assert.Equal(HttpStatusCode.BadRequest, await StatusAsync(s.Dean, path + "?overdue=1"));

        async Task<Guid> InsertAsync(string semester, int hours)
        {
            var name = plans ? "" : ",name";
            var value = plans ? "" : ",'Hội đồng'";
            await using var insert = database.Source.CreateCommand($"""
                INSERT INTO {table} (department_id,semester_id,status{name})
                SELECT @department,id,'DEPT_PROPOSED'{value} FROM semesters WHERE code=@semester RETURNING id
                """);
            insert.Parameters.AddWithValue("department", s.Department);
            insert.Parameters.AddWithValue("semester", semester);
            var id = (Guid)(await insert.ExecuteScalarAsync(TestContext.Current.CancellationToken))!;
            await SubmitAsync(id, hours);
            return id;
        }

        async Task SubmitAsync(Guid id, int hours)
        {
            await using var command = database.Source.CreateCommand("""
                INSERT INTO audit_logs (record_type,record_id,user_id,action,created_at)
                VALUES (@table,@id,@user,@action,now()-@hours*interval '1 hour')
                """);
            command.Parameters.AddWithValue("table", table);
            command.Parameters.AddWithValue("id", id);
            command.Parameters.AddWithValue("user", s.LecturerId);
            command.Parameters.AddWithValue("action", action);
            command.Parameters.AddWithValue("hours", hours);
            await command.ExecuteNonQueryAsync(TestContext.Current.CancellationToken);
        }
    }
}
