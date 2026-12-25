using System.Net;
using System.Text.Json;

namespace Fms.Api.Tests;

/// <summary>Granting a role can also set the department a person works in.</summary>
public sealed class WorkplaceTests
{
    private const string Workplace = "SELECT department_id FROM users WHERE id=@id";
    private readonly DatabaseFixture database;

    public WorkplaceTests(DatabaseFixture database)
    {
        Assert.SkipUnless(database.IsAvailable, "Set FMS_TEST_DB to run the workplace tests.");
        this.database = database;
    }

    [Fact]
    public async Task A_lecturers_department_is_stored_with_the_person()
    {
        var id = await database.CreateAccountAsync(UniqueCode());
        Assert.Equal(HttpStatusCode.NoContent, await GrantAsync(id, "Lecturer", database.OwnFaculty, database.OwnDepartment));
        Assert.Equal(database.OwnDepartment, await database.ReadAsync<Guid>(Workplace, id));
        Assert.True(await database.ReadAsync<bool>("SELECT department_id IS NULL FROM assignments WHERE user_id=@id", id));

        var change = Assert.Single(await database.ReadHistoryAsync(id));
        Assert.Equal(("user.department_changed", "users"), (change.Action, change.RecordType));
        Assert.Equal(database.UserFor("Admin"), change.UserId);
        Assert.Equal(JsonValueKind.Null, change.Old!.Value.GetProperty("departmentId").ValueKind);
        Assert.Equal(database.OwnDepartment, change.New!.Value.GetProperty("departmentId").GetGuid());
    }

    [Fact]
    public async Task A_lecturers_department_is_optional()
    {
        var id = await database.CreateAccountAsync(UniqueCode(), membership: database.OwnDepartment);
        Assert.Equal(HttpStatusCode.NoContent, await GrantAsync(id, "Lecturer", database.OwnFaculty, null));
        Assert.Equal(database.OwnDepartment, await database.ReadAsync<Guid>(Workplace, id));
        Assert.Empty(await database.ReadHistoryAsync(id));
    }

    [Fact]
    public async Task A_department_of_another_faculty_is_refused()
    {
        var id = await database.CreateAccountAsync(UniqueCode());
        Assert.Equal(HttpStatusCode.BadRequest, await GrantAsync(id, "Lecturer", database.OwnFaculty, database.OtherDepartment));
        Assert.Equal(HttpStatusCode.BadRequest, await GrantAsync(id, "Lecturer", database.OwnFaculty, Guid.NewGuid()));
        await AssertNothingSavedAsync(id);
    }

    [Fact]
    public async Task A_department_head_gets_a_workplace_only_when_it_is_empty()
    {
        var without = await database.CreateAccountAsync(UniqueCode());
        Assert.Equal(HttpStatusCode.NoContent, await GrantAsync(without, "DepartmentHead", database.OwnFaculty, database.OwnDepartment));
        Assert.Equal(database.OwnDepartment, await database.ReadAsync<Guid>(Workplace, without));
        Assert.Single(await database.ReadHistoryAsync(without));

        var existing = await database.CreateDepartmentAsync(database.OwnFaculty);
        var with = await database.CreateAccountAsync(UniqueCode(), membership: existing);
        Assert.Equal(HttpStatusCode.NoContent, await GrantAsync(with, "DepartmentHead", database.OwnFaculty, database.OwnDepartment));
        Assert.Equal(existing, await database.ReadAsync<Guid>(Workplace, with));
        Assert.Empty(await database.ReadHistoryAsync(with));
    }

    [Fact]
    public async Task An_admin_moves_a_person_from_another_faculty()
    {
        var id = await database.CreateAccountAsync(UniqueCode(), "Secretary", membership: database.OtherDepartment);
        Assert.Equal(HttpStatusCode.NoContent, await GrantAsync(id, "Lecturer", database.OwnFaculty, database.OwnDepartment));
        Assert.Equal(database.OwnDepartment, await database.ReadAsync<Guid>(Workplace, id));
    }

    [Fact]
    public async Task A_repeated_grant_only_sets_a_different_department()
    {
        var id = await database.CreateAccountAsync(UniqueCode(), "Lecturer");
        Assert.Equal(HttpStatusCode.NoContent, await GrantAsync(id, "Lecturer", database.OwnFaculty, database.OwnDepartment));
        Assert.Equal(database.OwnDepartment, await database.ReadAsync<Guid>(Workplace, id));
        Assert.Equal(HttpStatusCode.Conflict, await GrantAsync(id, "Lecturer", database.OwnFaculty, database.OwnDepartment));
        Assert.Equal(HttpStatusCode.Conflict, await GrantAsync(id, "Lecturer", database.OwnFaculty, null));

        Assert.Equal(1L, await database.ReadAsync<long>("SELECT count(*) FROM assignments WHERE user_id=@id", id));
        Assert.Equal("user.department_changed", Assert.Single(await database.ReadHistoryAsync(id)).Action);
    }

    private async Task AssertNothingSavedAsync(Guid id)
    {
        Assert.Equal(0L, await database.ReadAsync<long>("SELECT count(*) FROM assignments WHERE user_id=@id", id));
        Assert.Empty(await database.ReadHistoryAsync(id));
        Assert.Equal(0L, await database.ReadAsync<long>("SELECT count(*) FROM audit_logs WHERE new_value->>'userId'=@id::text", id));
    }

    private Task<HttpStatusCode> GrantAsync(Guid id, string role, Guid facultyId, Guid? departmentId) =>
        DatabaseFixture.WriteAsync(database.Admin, HttpMethod.Post, $"/api/v1/users/{id}/assignments", new { role, facultyId, departmentId });

    private static string UniqueCode() => $"test-{Guid.NewGuid():N}";
}
