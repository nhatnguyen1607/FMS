using System.Net;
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

    public static TheoryData<string> InvalidNames => new("", " x ", new string('x', 151), "\U0001F600", "a\0b");

    [Theory]
    [MemberData(nameof(InvalidNames))]
    public async Task Invalid_names_are_refused(string name)
    {
        Assert.Equal(HttpStatusCode.BadRequest, await WriteAsync(HttpMethod.Post, Faculties, new { name }));
        Assert.Equal(HttpStatusCode.BadRequest, await WriteAsync(HttpMethod.Put, $"{Faculties}/{database.OwnFaculty}", new { name }));
        Assert.Equal(HttpStatusCode.BadRequest, await WriteAsync(HttpMethod.Post, Departments, new { facultyId = database.OwnFaculty, name }));
        Assert.Equal(HttpStatusCode.BadRequest, await WriteAsync(HttpMethod.Put, $"{Departments}/{database.OwnDepartment}", new { name }));
    }

    [Fact]
    public async Task Names_are_trimmed_and_unique_without_case()
    {
        var name = UniqueName();
        var faculty = await SendAsync(HttpMethod.Post, Faculties, new { name = $"  {name} " });
        Assert.Equal(name, faculty.GetProperty("name").GetString());
        Assert.Equal(HttpStatusCode.Conflict, await WriteAsync(HttpMethod.Post, Faculties, new { name = name.ToUpperInvariant() }));
        var other = await database.CreateFacultyAsync();
        Assert.Equal(HttpStatusCode.Conflict, await WriteAsync(HttpMethod.Put, $"{Faculties}/{other}", new { name = name.ToUpperInvariant() }));

        var facultyId = faculty.GetProperty("id").GetGuid();
        var department = await SendAsync(HttpMethod.Post, Departments, new { facultyId, name = $" {name}  " });
        Assert.Equal((facultyId, name), (department.GetProperty("facultyId").GetGuid(), department.GetProperty("name").GetString()));
        Assert.Equal(HttpStatusCode.Conflict, await WriteAsync(HttpMethod.Post, Departments, new { facultyId, name = name.ToUpperInvariant() }));
        Assert.Equal(HttpStatusCode.OK, await WriteAsync(HttpMethod.Post, Departments, new { facultyId = other, name }));
        var second = await database.CreateDepartmentAsync(facultyId);
        Assert.Equal(HttpStatusCode.Conflict, await WriteAsync(HttpMethod.Put, $"{Departments}/{second}", new { name = name.ToUpperInvariant() }));
    }

    [Fact]
    public async Task Unknown_records_are_not_found_with_a_message()
    {
        var name = UniqueName();
        foreach (var (method, path, body) in new (HttpMethod, string, object?)[]
        {
            (HttpMethod.Put, $"{Faculties}/{Guid.NewGuid()}", new { name }),
            (HttpMethod.Delete, $"{Faculties}/{Guid.NewGuid()}", null),
            (HttpMethod.Post, Departments, new { facultyId = Guid.NewGuid(), name }),
            (HttpMethod.Put, $"{Departments}/{Guid.NewGuid()}", new { name }),
            (HttpMethod.Delete, $"{Departments}/{Guid.NewGuid()}", null),
        })
        {
            using var request = DatabaseFixture.CreateWriteRequest(method, path, body);
            using var response = await database.Admin.SendAsync(request, Cancel);
            Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
            var problem = await response.Content.ReadFromJsonAsync<JsonElement>(Cancel);
            Assert.StartsWith("Không tìm thấy", problem.GetProperty("detail").GetString());
        }
    }

    [Fact]
    public async Task Dean_changes_departments_only_in_their_own_faculty()
    {
        var name = UniqueName();
        var other = await database.CreateDepartmentAsync(database.OtherFaculty);

        Assert.Equal(HttpStatusCode.Forbidden, await WriteAsync(HttpMethod.Post, Departments,
            new { facultyId = database.OtherFaculty, name }, database.Dean));
        Assert.Equal(HttpStatusCode.Forbidden, await WriteAsync(HttpMethod.Post, Departments,
            new { facultyId = Guid.NewGuid(), name }, database.Dean));
        Assert.Equal(HttpStatusCode.NotFound, await WriteAsync(HttpMethod.Put, $"{Departments}/{other}", new { name }, database.Dean));
        Assert.Equal(HttpStatusCode.NotFound, await WriteAsync(HttpMethod.Delete, $"{Departments}/{other}", null, database.Dean));
        Assert.Empty(await database.ReadHistoryAsync(other));

        Assert.Equal(HttpStatusCode.OK, await WriteAsync(HttpMethod.Put, $"{Departments}/{other}", new { name }));
        Assert.Equal(HttpStatusCode.NoContent, await WriteAsync(HttpMethod.Delete, $"{Departments}/{other}", null));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task A_department_in_use_cannot_be_deleted(bool byAssignment)
    {
        var department = await database.CreateDepartmentAsync(database.OwnFaculty);
        if (byAssignment)
            await database.CreateAccountAsync(UniqueName(), "DepartmentHead", department: department);
        else
            await database.CreateAccountAsync(UniqueName(), membership: department);

        Assert.Equal(HttpStatusCode.Conflict, await WriteAsync(HttpMethod.Delete, $"{Departments}/{department}", null));
        Assert.Empty(await database.ReadHistoryAsync(department));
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

    private Task<HttpStatusCode> WriteAsync(HttpMethod method, string path, object? body, HttpClient? browser = null) =>
        DatabaseFixture.WriteAsync(browser ?? database.Admin, method, path, body);

    private async Task<JsonElement> SendAsync(HttpMethod method, string path, object body)
    {
        using var request = DatabaseFixture.CreateWriteRequest(method, path, body);
        using var response = await database.Admin.SendAsync(request, Cancel);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.Content.ReadFromJsonAsync<JsonElement>(Cancel);
    }

    private static string UniqueName() => $"test-{Guid.NewGuid():N}";
}
