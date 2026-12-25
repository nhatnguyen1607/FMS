using System.Net.Http.Json;
using System.Text.Json;

namespace Fms.Api.Tests;

public sealed class FacultyAdministrationTests
{
    private const string Faculties = "/api/v1/faculties";
    private const string Departments = "/api/v1/departments";
    private readonly DatabaseFixture database;
    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    public FacultyAdministrationTests(DatabaseFixture database)
    {
        Assert.SkipUnless(database.IsAvailable, "Set FMS_TEST_DB to run the faculty tests.");
        this.database = database;
    }

    [Fact]
    public async Task Lists_count_departments_and_different_people()
    {
        var faculty = await database.CreateFacultyAsync();
        var name = await database.ReadAsync<string>("SELECT name FROM faculties WHERE id=@id", faculty);
        var department = await database.CreateDepartmentAsync(faculty);
        await database.CreateDepartmentAsync(faculty);
        var person = await database.CreateAccountAsync(UniqueName(), "Lecturer", faculty, membership: department);
        await database.AddAssignmentAsync(person, "Secretary", faculty);
        await database.CreateAccountAsync(UniqueName(), membership: department);

        var faculties = await database.Admin.GetFromJsonAsync<JsonElement>(Faculties, Cancel);
        var listed = Assert.Single(faculties.EnumerateArray(), row => row.GetProperty("id").GetGuid() == faculty);
        Assert.Equal((2, 1), (listed.GetProperty("departmentCount").GetInt32(), listed.GetProperty("userCount").GetInt32()));

        var departments = await database.Admin.GetFromJsonAsync<JsonElement>(Departments, Cancel);
        var rows = departments.EnumerateArray().Where(row => row.GetProperty("facultyId").GetGuid() == faculty).ToArray();
        Assert.Equal(2, rows.Length);
        Assert.All(rows, row => Assert.Equal(name, row.GetProperty("facultyName").GetString()));
        Assert.Equal(2, Assert.Single(rows, row => row.GetProperty("id").GetGuid() == department).GetProperty("userCount").GetInt32());
    }

    private static string UniqueName() => $"test-{Guid.NewGuid():N}";
}
