using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace Fms.Api.Tests;

/// <summary>Granting a role can also set the department a person works in.</summary>
public sealed class WorkplaceTests
{
    private const string Workplace = "SELECT department_id FROM users WHERE id=@id";
    private readonly DatabaseFixture database;
    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    public WorkplaceTests(DatabaseFixture database)
    {
        Assert.SkipUnless(database.IsAvailable, "Set FMS_TEST_DB to run the workplace tests.");
        this.database = database;
    }

    [Theory]
    [InlineData("Dean")]
    [InlineData("Admin")]
    public async Task A_lecturers_department_is_stored_with_the_person(string role)
    {
        var id = await database.CreateAccountAsync(UniqueCode());
        Assert.Equal(HttpStatusCode.NoContent, await GrantAsync(role, id, "Lecturer", database.OwnFaculty, database.OwnDepartment));
        Assert.Equal(database.OwnDepartment, await database.ReadAsync<Guid>(Workplace, id));
        Assert.True(await database.ReadAsync<bool>("SELECT department_id IS NULL FROM assignments WHERE user_id=@id", id));

        var change = Assert.Single(await database.ReadHistoryAsync(id));
        Assert.Equal(("user.department_changed", "users"), (change.Action, change.RecordType));
        Assert.Equal(database.UserFor(role), change.UserId);
        Assert.Equal(JsonValueKind.Null, change.Old!.Value.GetProperty("departmentId").ValueKind);
        Assert.Equal(database.OwnDepartment, change.New!.Value.GetProperty("departmentId").GetGuid());
    }

    [Fact]
    public async Task A_lecturers_department_is_optional()
    {
        var id = await database.CreateAccountAsync(UniqueCode(), membership: database.OwnDepartment);
        Assert.Equal(HttpStatusCode.NoContent, await GrantAsync("Dean", id, "Lecturer", database.OwnFaculty, null));
        Assert.Equal(database.OwnDepartment, await database.ReadAsync<Guid>(Workplace, id));
        Assert.Empty(await database.ReadHistoryAsync(id));
    }

    [Fact]
    public async Task A_department_of_another_faculty_is_refused()
    {
        var id = await database.CreateAccountAsync(UniqueCode());
        Assert.Equal(HttpStatusCode.BadRequest, await GrantAsync("Admin", id, "Lecturer", database.OwnFaculty, database.OtherDepartment));
        Assert.Equal(HttpStatusCode.BadRequest, await GrantAsync("Dean", id, "Lecturer", database.OwnFaculty, Guid.NewGuid()));
        await AssertNothingSavedAsync(id, assignments: 0);
    }

    [Fact]
    public async Task A_department_head_gets_a_workplace_only_when_it_is_empty()
    {
        var without = await database.CreateAccountAsync(UniqueCode());
        Assert.Equal(HttpStatusCode.NoContent, await GrantAsync("Dean", without, "DepartmentHead", database.OwnFaculty, database.OwnDepartment));
        Assert.Equal(database.OwnDepartment, await database.ReadAsync<Guid>(Workplace, without));
        Assert.Single(await database.ReadHistoryAsync(without));

        var existing = await database.CreateDepartmentAsync(database.OwnFaculty);
        var with = await database.CreateAccountAsync(UniqueCode(), membership: existing);
        Assert.Equal(HttpStatusCode.NoContent, await GrantAsync("Dean", with, "DepartmentHead", database.OwnFaculty, database.OwnDepartment));
        Assert.Equal(existing, await database.ReadAsync<Guid>(Workplace, with));
        Assert.Empty(await database.ReadHistoryAsync(with));
    }

    [Fact]
    public async Task Only_an_admin_moves_a_person_from_another_faculty()
    {
        var id = await database.CreateAccountAsync(UniqueCode(), "Secretary", membership: database.OtherDepartment);
        using var request = CreateGrant(id, "Lecturer", database.OwnFaculty, database.OwnDepartment);
        using var response = await database.Dean.SendAsync(request, Cancel);
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>(Cancel);
        Assert.Equal("Người này đang thuộc Bộ môn của Khoa khác. Hãy liên hệ Admin IT.", problem.GetProperty("detail").GetString());
        Assert.Equal(database.OtherDepartment, await database.ReadAsync<Guid>(Workplace, id));
        await AssertNothingSavedAsync(id, assignments: 1);

        Assert.Equal(HttpStatusCode.NoContent, await GrantAsync("Admin", id, "Lecturer", database.OwnFaculty, database.OwnDepartment));
        Assert.Equal(database.OwnDepartment, await database.ReadAsync<Guid>(Workplace, id));
    }

    [Fact]
    public async Task A_repeated_grant_only_sets_a_different_department()
    {
        var id = await database.CreateAccountAsync(UniqueCode(), "Lecturer");
        Assert.Equal(HttpStatusCode.NoContent, await GrantAsync("Dean", id, "Lecturer", database.OwnFaculty, database.OwnDepartment));
        Assert.Equal(database.OwnDepartment, await database.ReadAsync<Guid>(Workplace, id));
        Assert.Equal(HttpStatusCode.Conflict, await GrantAsync("Dean", id, "Lecturer", database.OwnFaculty, database.OwnDepartment));
        Assert.Equal(HttpStatusCode.Conflict, await GrantAsync("Dean", id, "Lecturer", database.OwnFaculty, null));

        Assert.Equal(1L, await database.ReadAsync<long>("SELECT count(*) FROM assignments WHERE user_id=@id", id));
        Assert.Equal("user.department_changed", Assert.Single(await database.ReadHistoryAsync(id)).Action);
    }

    private async Task AssertNothingSavedAsync(Guid id, long assignments)
    {
        Assert.Equal(assignments, await database.ReadAsync<long>("SELECT count(*) FROM assignments WHERE user_id=@id", id));
        Assert.Empty(await database.ReadHistoryAsync(id));
        Assert.Equal(0L, await database.ReadAsync<long>("SELECT count(*) FROM audit_logs WHERE new_value->>'userId'=@id::text", id));
    }

    private async Task<HttpStatusCode> GrantAsync(string actor, Guid id, string role, Guid facultyId, Guid? departmentId)
    {
        using var request = CreateGrant(id, role, facultyId, departmentId);
        using var response = await database.BrowserFor(actor).SendAsync(request, Cancel);
        return response.StatusCode;
    }

    private static HttpRequestMessage CreateGrant(Guid id, string role, Guid facultyId, Guid? departmentId) =>
        DatabaseFixture.CreateWriteRequest(HttpMethod.Post, $"/api/v1/users/{id}/assignments", new { role, facultyId, departmentId });

    private static string UniqueCode() => $"test-{Guid.NewGuid():N}";
}
