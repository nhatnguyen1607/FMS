using System.Text.Json;
using Fms.EOffice.Data;
using static Fms.Api.Tests.EOfficeScenario;

namespace Fms.Api.Tests;

public sealed class RequestListTests(DatabaseFixture database)
{
    [Fact]
    public async Task Counts_keep_scope_and_search_but_ignore_status_waiting_and_overdue()
    {
        using var scenario = await CreateAsync(database);
        var first = await scenario.CreateRequestAsync(Form(submit: true, title: "A %_ đơn cũ"));
        var second = await scenario.CreateRequestAsync(Form(submit: true, title: "B %_ đơn mới"));
        var rejected = await scenario.CreateRequestAsync(Form(submit: true, title: "C %_ đơn từ chối"));
        await scenario.CreateRequestAsync(Form(submit: true, title: "D xx đơn khác"));
        Assert.Equal(Done, (await scenario.MoveAsync(scenario.Head, rejected, "reject", "Cần bổ sung")).Status);
        await using var age = database.Source.CreateCommand("""
            UPDATE request_steps SET received_at=now()-interval '49 hours' WHERE request_id=@id AND step_no=1
            """);
        age.Parameters.AddWithValue("id", first);
        await age.ExecuteNonQueryAsync(Cancel);

        var prefix = $"{Requests}?search=%25_&kind=LEAVE&departmentId={scenario.Department}&pageSize=1";
        var page = await GetAsync(scenario.Head, prefix);
        Assert.Equal(3, page.GetProperty("total").GetInt32());
        Assert.Equal(first, FirstId(page));
        Assert.Equal(second, FirstId(await GetAsync(scenario.Head, prefix + "&page=2")));
        Assert.Equal(rejected, FirstId(await GetAsync(scenario.Head, prefix + "&page=3")));
        page = await GetAsync(scenario.Head, prefix + "&status=PENDING&waiting=true&overdue=true");
        Assert.Equal(1, page.GetProperty("total").GetInt32());
        Assert.Equal(first, FirstId(page));
        Assert.Equal(0, (await GetAsync(scenario.Vice, prefix + "&overdue=true")).GetProperty("total").GetInt32());
        age.Parameters["id"].Value = second;
        await age.ExecuteNonQueryAsync(Cancel);
        var overdue = await GetAsync(scenario.Secretary, prefix + "&overdue=true");
        Assert.Equal(2, overdue.GetProperty("total").GetInt32());
        Assert.Equal(first, FirstId(overdue));
        var counts = page.GetProperty("counts");
        Assert.Equal(1, counts.GetProperty("rejected").GetInt32());
        Assert.Equal(2, counts.GetProperty("waiting").GetInt32());
        Assert.Equal(1, counts.GetProperty("overdue").GetInt32());
        Assert.Equal(0, (await GetAsync(scenario.Head, prefix + "&mine=true")).GetProperty("total").GetInt32());
    }

    [Fact]
    public async Task Overdue_is_strictly_more_than_48_hours_at_the_postgres_clock()
    {
        using var scenario = await CreateAsync(database);
        await using var command = database.Source.CreateCommand($"""
            SELECT {RequestSql.Overdue}
            FROM (VALUES (now()-interval '48 hours'), (now()-interval '48 hours 1 microsecond')) s(received_at)
            ORDER BY s.received_at DESC
            """);
        await using var rows = await command.ExecuteReaderAsync(Cancel);
        Assert.True(await rows.ReadAsync(Cancel));
        Assert.False(rows.GetBoolean(0));
        Assert.True(await rows.ReadAsync(Cancel));
        Assert.True(rows.GetBoolean(0));
    }

    private static Guid FirstId(JsonElement page) =>
        Assert.Single(page.GetProperty("items").EnumerateArray()).GetProperty("id").GetGuid();
}
