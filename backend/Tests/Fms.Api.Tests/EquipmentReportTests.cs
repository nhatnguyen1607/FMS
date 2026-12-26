using System.Net;
using static Fms.Api.Tests.LabScenario;

namespace Fms.Api.Tests;

public sealed class EquipmentReportTests(DatabaseFixture database)
{
    [Fact]
    public async Task Open_reports_include_work_in_progress_oldest_first()
    {
        using var lab = await CreateAsync(database);
        async Task<Guid> ReportAsync()
        {
            var equipment = await lab.NewEquipmentAsync($"E-{Guid.NewGuid():N}");
            var input = new { equipmentId = equipment, description = "Không khởi động" };
            return Id(await SendAsync(lab.Author, HttpMethod.Post, Reports, input));
        }
        var first = await ReportAsync();
        var second = await ReportAsync();
        var url = $"{Reports}?roomId={lab.Room}";
        var all = await GetAsync(lab.Secretary, url);
        Assert.Equal(second, all.GetProperty("items")[0].GetProperty("id").GetGuid());
        var version = all.GetProperty("items")[1].GetProperty("version").GetString();
        Assert.Equal(Done, (await SendAsync(lab.Secretary, HttpMethod.Post, $"{Reports}/{first}/start", new { condition = "BROKEN", version })).Status);
        var page = await GetAsync(lab.Secretary, url + "&status=OPEN");
        Assert.Equal(2, page.GetProperty("total").GetInt32());
        Assert.Equal([first, second], page.GetProperty("items").EnumerateArray().Select(row => row.GetProperty("id").GetGuid()));
        var (_, other) = await lab.PersonAsync("Secretary", faculty: database.OtherFaculty);
        Assert.Equal(0, (await GetAsync(other, url + "&status=OPEN")).GetProperty("total").GetInt32());
    }

    [Fact]
    public async Task A_stopped_room_can_receive_reports_and_only_the_faculty_secretary_handles_them()
    {
        using var lab = await CreateAsync(database);
        Assert.Equal(Done, (await lab.StopAsync(await VersionAsync(lab.Admin, $"{Rooms}/{lab.Room}"))).Status);
        var code = $"E-{Guid.NewGuid():N}";
        var equipment = await lab.NewEquipmentAsync(code);
        var invalid = new { equipmentId = equipment, description = "x" };
        Assert.Equal(HttpStatusCode.BadRequest, (await SendAsync(lab.Author, HttpMethod.Post, Reports, invalid)).Status);
        var input = new { equipmentId = equipment, description = "Máy không khởi động" };
        Assert.Equal(HttpStatusCode.Forbidden, (await SendAsync(lab.Admin, HttpMethod.Post, Reports, input)).Status);
        var (_, outsider) = await lab.PersonAsync("Secretary", faculty: database.OtherFaculty);
        var (_, wrongPortfolio) = await lab.PersonAsync("ViceDean", portfolio: "training");
        Assert.Equal(HttpStatusCode.NotFound, (await SendAsync(outsider, HttpMethod.Post, Reports, input)).Status);
        Assert.Equal(HttpStatusCode.Forbidden, (await SendAsync(wrongPortfolio, HttpMethod.Post, Reports, input)).Status);
        var report = Id(await SendAsync(lab.Author, HttpMethod.Post, Reports, input));
        var path = $"{Reports}/{report}";
        var (_, colleague) = await lab.PersonAsync("Lecturer", membership: lab.Department);
        var (_, head) = await lab.PersonAsync("DepartmentHead", department: lab.Department);
        foreach (var browser in new[] { colleague, head, outsider })
            Assert.Equal(0, (await GetAsync(browser, Reports)).GetProperty("total").GetInt32());
        var page = await GetAsync(lab.Secretary, $"{Reports}?roomId={lab.Room}&facultyId={lab.Faculty}&search={code}&status=NEW&pageSize=1");
        Assert.Equal(1, page.GetProperty("counts").GetProperty("new").GetInt32());
        var row = page.GetProperty("items")[0];
        Assert.True(row.GetProperty("actions").GetProperty("canStart").GetBoolean());
        Assert.False(row.GetProperty("actions").GetProperty("canFinish").GetBoolean());
        var version = row.GetProperty("version").GetString()!;
        Assert.Contains("equipment_report.created", await RequestWorkflowTests.KindsAsync(lab.Secretary, report));
        Assert.Empty(await RequestWorkflowTests.KindsAsync(lab.Author, report));

        Assert.Equal(1, (await GetAsync(lab.Author, $"{Reports}?id={report}")).GetProperty("total").GetInt32());
        Assert.Equal(0, (await GetAsync(lab.Author, $"{Reports}?id={Guid.NewGuid()}")).GetProperty("total").GetInt32());
        Assert.Equal(0, (await GetAsync(colleague, $"{Reports}?id={report}")).GetProperty("total").GetInt32());

        var start = new { condition = "BROKEN", version };
        Assert.Equal(HttpStatusCode.Forbidden, (await SendAsync(lab.Vice, HttpMethod.Post, $"{path}/start", start)).Status);
        Assert.Equal(HttpStatusCode.NotFound, (await SendAsync(outsider, HttpMethod.Post, $"{path}/start", start)).Status);
        Assert.Equal(HttpStatusCode.Conflict, (await SendAsync(lab.Secretary, HttpMethod.Post, $"{path}/finish", start)).Status);
        Assert.Equal(HttpStatusCode.BadRequest, (await SendAsync(lab.Secretary, HttpMethod.Post, $"{path}/start", new { condition = "OTHER", version })).Status);
        Assert.Equal(Done, (await SendAsync(lab.Secretary, HttpMethod.Post, $"{path}/start", start)).Status);
        Assert.Equal(HttpStatusCode.Conflict, (await SendAsync(lab.Secretary, HttpMethod.Post, $"{path}/start", start)).Status);
        row = (await GetAsync(lab.Secretary, $"{Reports}?roomId={lab.Room}")).GetProperty("items")[0];
        Assert.Equal("BROKEN", row.GetProperty("equipment").GetProperty("condition").GetString());
        Assert.True(row.GetProperty("actions").GetProperty("canFinish").GetBoolean());
        version = row.GetProperty("version").GetString()!;
        Assert.Equal(HttpStatusCode.BadRequest, (await SendAsync(lab.Secretary, HttpMethod.Post, $"{path}/finish", new { condition = "WORKING", version })).Status);
        Assert.Equal(Done, (await SendAsync(lab.Secretary, HttpMethod.Post, $"{path}/finish",
            new { outcome = "Đã thay nguồn điện", condition = "WORKING", version })).Status);
        Assert.Contains("equipment_report.started", await RequestWorkflowTests.KindsAsync(lab.Author, report));
        Assert.Contains("equipment_report.finished", await RequestWorkflowTests.KindsAsync(lab.Author, report));
        Assert.Equal(["equipment_report.created", "equipment_report.started", "equipment_report.finished"],
            (await database.ReadHistoryAsync(report)).Select(entry => entry.Action));

        var item = (await GetAsync(lab.Admin, $"{Rooms}/{lab.Room}")).GetProperty("equipment")[0];
        Assert.Equal(0, item.GetProperty("openReports").GetInt32());
        version = item.GetProperty("version").GetString()!;
        Refused(await SendAsync(lab.Admin, HttpMethod.Delete, $"{Equipment}/{equipment}?version={Uri.EscapeDataString(version)}"),
            HttpStatusCode.Conflict, "Thiết bị đã có phiếu báo hỏng nên không xóa được.");
        var history = await GetAsync(lab.Admin, $"/api/v1/audit-logs?recordType=equipment_reports&search={code}");
        Assert.All(history.GetProperty("items").EnumerateArray(), row =>
            Assert.Equal($"Máy hiện sóng ({code})", row.GetProperty("recordName").GetString()));
    }
}
