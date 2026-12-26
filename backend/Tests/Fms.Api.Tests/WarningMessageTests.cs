using System.Net;
using Fms.Shared.Infrastructure;
using static Fms.Api.Tests.AdvisingScenario;

namespace Fms.Api.Tests;

public sealed class WarningMessageTests(DatabaseFixture database)
{
    private const string Messages = "/api/v1/notifications";

    [Fact]
    public async Task Warning_messages_are_readable_only_while_the_person_advises_the_class()
    {
        using var scenario = await CreateAsync(database);
        var warning = await SendAsync(scenario, scenario.AdviserId, "class_warnings.received", scenario.ClassId);
        var assigned = await SendAsync(scenario, scenario.AdviserId, "class_adviser.received", scenario.ClassId);
        await AssertReadableAsync(scenario.Lecturer, warning, assigned);

        await scenario.SqlAsync<int>($"UPDATE class_advisers SET ends_on={VietnamDate.Today}-1 WHERE lecturer_id=@id; SELECT 1",
            ("id", scenario.AdviserId));
        await AssertReadableAsync(scenario.Lecturer, assigned);
        Assert.Equal(HttpStatusCode.NotFound, await ReadAsync(scenario.Lecturer, warning));
        Assert.Equal(HttpStatusCode.NoContent,
            await DatabaseFixture.WriteAsync(scenario.Lecturer, HttpMethod.Post, $"{Messages}/read-all"));
        await AssertReadableAsync(scenario.Lecturer);
        Assert.True(await scenario.SqlAsync<bool>("SELECT read_at IS NULL FROM notifications WHERE id=@id", ("id", warning)));

        await scenario.SqlAsync<int>($"UPDATE class_advisers SET ends_on={VietnamDate.Today} WHERE lecturer_id=@id; SELECT 1",
            ("id", scenario.AdviserId));
        await AssertReadableAsync(scenario.Lecturer, warning);
        Assert.Equal(HttpStatusCode.NoContent, await ReadAsync(scenario.Lecturer, warning));
    }

    [Theory]
    [InlineData("Admin", false)]
    [InlineData("ViceDean", false)]
    [InlineData("DepartmentHead", true)]
    [InlineData("Lecturer", true)]
    public async Task An_adviser_reads_warning_messages_only_in_a_role_that_may_see_warnings(string role, bool readable)
    {
        using var scenario = await CreateAsync(database);
        var (person, browser) = await scenario.PersonAsync(role, portfolio: role == "ViceDean" ? "research" : null);
        await scenario.SqlAsync<int>($"""
            UPDATE users SET department_id=@department WHERE id=@person;
            INSERT INTO class_advisers (class_id, lecturer_id, starts_on) VALUES (@class, @person, {VietnamDate.Today});
            SELECT 1
            """, ("class", scenario.EmptyClass), ("person", person), ("department", scenario.Department));
        var warning = await SendAsync(scenario, person, "class_warnings.received", scenario.EmptyClass);
        await AssertReadableAsync(browser, readable ? [warning] : []);
        Assert.Equal(readable ? HttpStatusCode.NoContent : HttpStatusCode.NotFound, await ReadAsync(browser, warning));
    }

    private static Task<Guid> SendAsync(AdvisingScenario scenario, Guid person, string kind, Guid classId) => scenario.SqlAsync<Guid>("""
        INSERT INTO notifications (user_id, kind, record_type, record_id) VALUES (@person, @kind, 'student_classes', @class) RETURNING id
        """, ("person", person), ("kind", kind), ("class", classId));

    private static Task<HttpStatusCode> ReadAsync(HttpClient browser, Guid id) =>
        DatabaseFixture.WriteAsync(browser, HttpMethod.Post, $"{Messages}/{id}/read");

    private static async Task AssertReadableAsync(HttpClient browser, params Guid[] unread)
    {
        var page = await GetAsync(browser, $"{Messages}?state=unread");
        Assert.Equal(unread.Order(), page.GetProperty("items").EnumerateArray().Select(item => item.GetProperty("id").GetGuid()).Order());
        Assert.Equal(unread.Length, page.GetProperty("total").GetInt32());
        Assert.Equal(unread.Length, page.GetProperty("unread").GetInt32());
        Assert.Equal(unread.Length, (await GetAsync(browser, $"{Messages}/unread-count")).GetProperty("unread").GetInt32());
    }
}
