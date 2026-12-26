using System.Net;
using static Fms.Api.Tests.LabScenario;

namespace Fms.Api.Tests;

public sealed class LabPermissionTests(DatabaseFixture database)
{
    [Fact]
    public async Task Every_endpoint_checks_login_portfolio_role_scope_and_the_write_header()
    {
        using var lab = await CreateAsync(database);
        using var guest = database.CreateBrowser();
        var (_, head) = await lab.PersonAsync("DepartmentHead", department: lab.Department);
        var (_, dean) = await lab.PersonAsync("Dean");
        var (_, unrelated) = await lab.PersonAsync("ViceDean", portfolio: "training");
        var (_, foreign) = await lab.PersonAsync("Secretary", faculty: database.OtherFaculty);
        var missing = Guid.NewGuid();
        var equipment = await lab.NewEquipmentAsync($"E-{Guid.NewGuid():N}");
        var booking = await lab.BookAsync();
        var readers = new (string Path, string Right)[]
        {
            (Rooms, "read"), ($"{Rooms}/options", "book"), ($"{Rooms}/{lab.Room}", "scoped"),
            ($"{Rooms}/{lab.Room}/schedule", "scoped"), (Bookings, "read"),
            ($"{Bookings}/{booking}", "scoped"), (Reports, "read"),
        };
        var writers = new (HttpMethod Method, string Path, string Right, object? Body)[]
        {
            (HttpMethod.Post, Rooms, "manage", new { facultyId = missing, code = "M-" + lab.Code, name = "Phòng mới", capacity = 30, inUse = true }),
            (HttpMethod.Put, $"{Rooms}/{missing}", "manage", new { name = "Phòng mới", capacity = 30, inUse = true }),
            (HttpMethod.Delete, $"{Rooms}/{missing}", "manage", null),
            (HttpMethod.Post, $"{Rooms}/{missing}/equipment", "manage", new { code = "E", name = "Thiết bị", quantity = 1, condition = "WORKING" }),
            (HttpMethod.Put, $"{Equipment}/{missing}", "manage", new { code = "E", name = "Thiết bị", quantity = 1, condition = "WORKING" }),
            (HttpMethod.Delete, $"{Equipment}/{missing}", "manage", null),
            (HttpMethod.Post, Bookings, "book", lab.Draft(room: missing)),
            (HttpMethod.Put, $"{Bookings}/{missing}", "book", lab.Draft()),
            (HttpMethod.Post, $"{Bookings}/{missing}/approve", "decide", new { version = (string?)null }),
            (HttpMethod.Post, $"{Bookings}/{missing}/reject", "decide", new { reason = "Lý do", version = (string?)null }),
            (HttpMethod.Post, $"{Bookings}/{missing}/cancel", "book", new { version = (string?)null }),
            (HttpMethod.Post, Reports, "report", new { equipmentId = missing, description = "Thiết bị không hoạt động" }),
            (HttpMethod.Post, $"{Reports}/{missing}/start", "handle", new { condition = "BROKEN" }),
            (HttpMethod.Post, $"{Reports}/{missing}/finish", "handle", new { condition = "WORKING", outcome = "Đã sửa" }),
        };
        (HttpClient Browser, string[] Rights)[] roles =
        [
            (lab.Admin, ["read", "scoped", "manage"]),
            (dean, ["read", "scoped", "report"]),
            (lab.Vice, ["read", "scoped", "decide", "report"]),
            (head, ["read", "scoped", "book", "report"]),
            (lab.Author, ["read", "scoped", "book", "report"]),
            (lab.Secretary, ["read", "scoped", "book", "decide", "report", "handle"]),
            (foreign, ["read", "book", "decide", "report", "handle"]),
            (unrelated, []),
        ];

        foreach (var (path, right) in readers)
        {
            Assert.Equal(HttpStatusCode.Unauthorized, await StatusAsync(guest, path));
            foreach (var (browser, rights) in roles)
            {
                var expected = rights.Contains(right) ? HttpStatusCode.OK
                    : browser == foreign && right == "scoped" ? HttpStatusCode.NotFound : HttpStatusCode.Forbidden;
                Assert.Equal(expected, await StatusAsync(browser, path));
            }
        }

        foreach (var (method, path, right, body) in writers)
        {
            Assert.Equal(HttpStatusCode.Unauthorized, await DatabaseFixture.WriteAsync(guest, method, path, body));
            var actor = roles.First(role => role.Rights.Contains(right)).Browser;
            using var request = DatabaseFixture.CreateWriteRequest(method, path, body, includeHeader: false);
            using var response = await actor.SendAsync(request, Cancel);
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            foreach (var (browser, rights) in roles)
            {
                var expected = rights.Contains(right) ? HttpStatusCode.NotFound : HttpStatusCode.Forbidden;
                Assert.Equal(expected, await DatabaseFixture.WriteAsync(browser, method, path, body));
            }
        }

        Assert.Equal(HttpStatusCode.NotFound, await DatabaseFixture.WriteAsync(foreign, HttpMethod.Post, Bookings, lab.Draft()));
        Assert.Equal(HttpStatusCode.NotFound, await DatabaseFixture.WriteAsync(foreign, HttpMethod.Post, Reports,
            new { equipmentId = equipment, description = "Thiết bị không hoạt động" }));
    }
}
