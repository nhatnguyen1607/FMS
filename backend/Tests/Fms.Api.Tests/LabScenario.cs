using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Fms.Shared.Infrastructure;

namespace Fms.Api.Tests;

internal sealed class LabScenario(DatabaseFixture database) : IDisposable
{
    internal const string Rooms = "/api/v1/labs/rooms";
    internal const string Bookings = "/api/v1/labs/bookings";
    internal const string Reports = "/api/v1/labs/reports";
    internal const string Equipment = "/api/v1/labs/equipment";
    internal const HttpStatusCode Done = HttpStatusCode.NoContent;
    private readonly List<HttpClient> browsers = [];

    internal Guid Faculty { get; private set; }
    internal Guid Department { get; private set; }
    internal Guid AuthorId { get; private set; }
    internal Guid Room { get; private set; }
    internal string Code { get; } = $"A101-{Guid.NewGuid():N}";
    internal DateOnly Today { get; private set; }
    internal HttpClient Author { get; private set; } = null!;
    internal HttpClient Secretary { get; private set; } = null!;
    internal HttpClient Vice { get; private set; } = null!;
    internal HttpClient Admin => database.Admin;
    internal static CancellationToken Cancel => TestContext.Current.CancellationToken;

    internal static async Task<LabScenario> CreateAsync(DatabaseFixture database, bool approvers = true, EOfficeScenario? office = null)
    {
        Assert.SkipUnless(database.IsAvailable, "Set FMS_TEST_DB to run the laboratory tests.");
        var scenario = new LabScenario(database);
        scenario.Faculty = office?.Faculty ?? await database.CreateFacultyAsync();
        scenario.Department = office?.Department ?? await database.CreateDepartmentAsync(scenario.Faculty);
        if (office is null)
            (scenario.AuthorId, scenario.Author) = await scenario.PersonAsync("Lecturer", membership: scenario.Department);
        else
            (scenario.AuthorId, scenario.Author) = (office.AuthorId, office.Author);
        if (approvers)
        {
            (_, scenario.Secretary) = await scenario.PersonAsync("Secretary");
            (_, scenario.Vice) = await scenario.PersonAsync("ViceDean", portfolio: "facilities");
        }
        scenario.Today = await database.ReadAsync<DateOnly>($"SELECT {VietnamDate.Today} WHERE @id IS NOT NULL", scenario.Faculty);
        scenario.Room = await scenario.NewRoomAsync();
        return scenario;
    }

    internal async Task<(Guid Id, HttpClient Browser)> PersonAsync(string role, Guid? department = null, Guid? membership = null,
        Guid? faculty = null, string? portfolio = null)
    {
        var id = await database.CreateAccountAsync($"lab-{Guid.NewGuid():N}", role, faculty ?? Faculty, department, portfolio, membership);
        var browser = database.SignIn(id);
        browsers.Add(browser);
        return (id, browser);
    }

    internal async Task<Guid> NewRoomAsync(string? code = null, bool inUse = true) =>
        Id(await SendAsync(Admin, HttpMethod.Post, Rooms, new { facultyId = Faculty, code = code ?? Code, name = "Phòng thực hành", capacity = 30, inUse }));

    internal async Task<Guid> NewEquipmentAsync(string code) => Id(await SendAsync(Admin, HttpMethod.Post, $"{Rooms}/{Room}/equipment",
        new { code, name = "Máy hiện sóng", quantity = 2, condition = "WORKING" }));

    internal object Draft(DateOnly? day = null, short first = 4, short last = 6, string purpose = "Thực hành môn học", int peopleCount = 20,
        Guid? room = null, string? version = null) =>
        new { roomId = room ?? Room, usedOn = day ?? Today.AddDays(1), firstPeriod = first, lastPeriod = last, purpose, peopleCount, version };

    internal async Task<Guid> BookAsync(HttpClient? author = null, object? draft = null) =>
        Id(await SendAsync(author ?? Author, HttpMethod.Post, Bookings, draft ?? Draft()));

    internal async Task<HttpStatusCode> DecideAsync(Guid id, string action = "approve", HttpClient? actor = null, string? version = null,
        string? reason = null)
    {
        var response = await SendAsync(actor ?? Secretary, HttpMethod.Post, $"{Bookings}/{id}/{action}",
            new { version = version ?? await VersionAsync(Secretary, $"{Bookings}/{id}"), reason });
        return response.Status;
    }

    internal Task<(HttpStatusCode Status, JsonElement Body)> StopAsync(string version) => SendAsync(Admin, HttpMethod.Put, $"{Rooms}/{Room}",
        new { name = "Phòng thực hành", capacity = 30, inUse = false, version });

    internal static async Task<string> VersionAsync(HttpClient browser, string path) =>
        (await GetAsync(browser, path)).GetProperty("version").GetString()!;

    internal static Guid Id((HttpStatusCode Status, JsonElement Body) result)
    {
        Assert.Equal(HttpStatusCode.OK, result.Status);
        return result.Body.GetProperty("id").GetGuid();
    }

    internal static Task<JsonElement> GetAsync(HttpClient browser, string path) => EOfficeScenario.GetAsync(browser, path);
    internal static Task<HttpStatusCode> StatusAsync(HttpClient browser, string path) => EOfficeScenario.StatusAsync(browser, path);

    internal static async Task<(HttpStatusCode Status, JsonElement Body)> SendAsync(HttpClient browser, HttpMethod method, string path,
        object? input = null, bool header = true)
    {
        using var request = DatabaseFixture.CreateWriteRequest(method, path, input, header);
        using var response = await browser.SendAsync(request, Cancel);
        return (response.StatusCode, response.StatusCode == Done ? default : await response.Content.ReadFromJsonAsync<JsonElement>(Cancel));
    }

    internal static void Refused((HttpStatusCode Status, JsonElement Body) result, HttpStatusCode status, string detail)
    {
        Assert.Equal(status, result.Status);
        Assert.Equal(detail, result.Body.GetProperty("detail").GetString());
    }

    public void Dispose()
    {
        foreach (var browser in browsers) browser.Dispose();
    }
}
