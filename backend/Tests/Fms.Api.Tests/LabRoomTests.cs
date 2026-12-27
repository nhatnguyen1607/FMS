using System.Net;
using static Fms.Api.Tests.LabScenario;

namespace Fms.Api.Tests;

public sealed class LabRoomTests(DatabaseFixture database)
{
    [Fact]
    public async Task Capacity_must_fit_pending_and_approved_bookings_from_today()
    {
        using var lab = await CreateAsync(database);
        var approved = await lab.BookAsync(draft: lab.Draft(peopleCount: 26));
        Assert.Equal(Done, await lab.DecideAsync(approved));
        await lab.BookAsync(draft: lab.Draft(day: lab.Today, peopleCount: 21));
        var path = $"{Rooms}/{lab.Room}";
        var version = await VersionAsync(lab.Admin, path);
        object Room(int capacity) => new { name = "Phòng thực hành", capacity, inUse = true, version };
        Refused(await SendAsync(lab.Admin, HttpMethod.Put, path, Room(20)), HttpStatusCode.Conflict,
            "Có 2 lịch đặt vượt sức chứa mới, đông nhất là 26 người.");
        Assert.Equal(Done, (await SendAsync(lab.Admin, HttpMethod.Put, path, Room(26))).Status);
    }

    [Fact]
    public async Task Rooms_and_equipment_apply_permissions_versions_and_reference_checks()
    {
        using var lab = await CreateAsync(database);
        using var guest = database.CreateBrowser();
        Assert.Equal(HttpStatusCode.Unauthorized, await StatusAsync(guest, Rooms));
        using var response = await lab.Author.GetAsync($"{Rooms}/{lab.Room}", Cancel);
        Assert.True(response.Headers.CacheControl!.NoStore);
        var room = await GetAsync(lab.Author, $"{Rooms}/{lab.Room}");
        Assert.False(room.GetProperty("actions").GetProperty("canManage").GetBoolean());
        Assert.True(room.GetProperty("actions").GetProperty("canBook").GetBoolean());
        var (_, foreign) = await lab.PersonAsync("Dean", faculty: database.OtherFaculty);
        var (_, training) = await lab.PersonAsync("ViceDean", portfolio: "training");
        Assert.Equal(HttpStatusCode.NotFound, await StatusAsync(foreign, $"{Rooms}/{lab.Room}"));
        Assert.Equal(HttpStatusCode.NotFound, await StatusAsync(foreign, $"{Rooms}/{lab.Room}/schedule"));
        Assert.Equal(HttpStatusCode.Forbidden, await StatusAsync(training, Rooms));
        Assert.Equal(HttpStatusCode.Forbidden, await StatusAsync(lab.Admin, $"{Rooms}/options"));
        Assert.Single((await GetAsync(lab.Author, $"{Rooms}/options")).EnumerateArray());

        var input = new { facultyId = lab.Faculty, code = lab.Code.Replace("A101", "a 101"), name = "Phòng khác", capacity = 30, inUse = true };
        Assert.Equal(HttpStatusCode.BadRequest, (await SendAsync(lab.Admin, HttpMethod.Post, Rooms, input, false)).Status);
        Assert.Equal(HttpStatusCode.Forbidden, (await SendAsync(lab.Secretary, HttpMethod.Post, Rooms, input)).Status);
        Refused(await SendAsync(lab.Admin, HttpMethod.Post, Rooms, input), HttpStatusCode.Conflict, "Mã phòng này đã có.");
        var version = room.GetProperty("version").GetString()!;
        var booking = await lab.BookAsync();
        Refused(await lab.StopAsync(version), HttpStatusCode.Conflict,
            "Phòng còn lịch đặt từ hôm nay trở đi. Hãy hủy hoặc từ chối các lịch đó trước.");
        Assert.Equal(Done, await lab.DecideAsync(booking, "cancel", lab.Author));
        var past = await lab.BookAsync();
        await database.ReadAsync<Guid>("UPDATE lab_bookings SET used_on=used_on-3 WHERE id=@id RETURNING id", past);
        Refused(await SendAsync(lab.Admin, HttpMethod.Put, $"{Rooms}/{lab.Room}", new { code = "Mới", name = "Phòng thực hành", capacity = 30, inUse = true, version }),
            HttpStatusCode.BadRequest, "Không thể đổi mã phòng hoặc Khoa của phòng.");
        Assert.Equal(Done, (await lab.StopAsync(version)).Status);
        Assert.Equal(HttpStatusCode.Conflict, (await lab.StopAsync(version)).Status);
        Assert.Empty((await GetAsync(lab.Author, $"{Rooms}/options")).EnumerateArray());
        Assert.Equal(HttpStatusCode.OK, await StatusAsync(lab.Author, $"{Rooms}/{lab.Room}/schedule"));
        version = await VersionAsync(lab.Admin, $"{Rooms}/{lab.Room}");
        Refused(await SendAsync(lab.Admin, HttpMethod.Delete, $"{Rooms}/{lab.Room}?version={Uri.EscapeDataString(version)}"),
            HttpStatusCode.Conflict, "Phòng đã có thiết bị hoặc lịch đặt nên không xóa được. Hãy chuyển sang ngừng dùng.");

        var code = $"M-{Guid.NewGuid():N}";
        var equipment = await lab.NewEquipmentAsync(code);
        Refused(await SendAsync(lab.Admin, HttpMethod.Post, $"{Rooms}/{lab.Room}/equipment",
            new { code = code.ToLowerInvariant(), name = "Thiết bị khác", quantity = 1, condition = "WORKING" }),
            HttpStatusCode.Conflict, "Mã thiết bị này đã có.");
        var item = (await GetAsync(lab.Admin, $"{Rooms}/{lab.Room}")).GetProperty("equipment")[0];
        var equipmentVersion = item.GetProperty("version").GetString()!;
        var update = new { code, name = "Máy mới", quantity = 3, condition = "BROKEN", version = equipmentVersion };
        Assert.Equal(Done, (await SendAsync(lab.Admin, HttpMethod.Put, $"{Equipment}/{equipment}", update)).Status);
        Assert.Equal(HttpStatusCode.Conflict, (await SendAsync(lab.Admin, HttpMethod.Put, $"{Equipment}/{equipment}", update)).Status);
        var page = await GetAsync(lab.Admin, $"{Rooms}?facultyId={lab.Faculty}&search={lab.Code}&inUse=false&pageSize=1");
        Assert.Equal(1, page.GetProperty("total").GetInt32());
        Assert.Equal(1, page.GetProperty("counts").GetProperty("broken").GetInt32());
        Assert.Equal(1, page.GetProperty("counts").GetProperty("stopped").GetInt32());
        item = (await GetAsync(lab.Admin, $"{Rooms}/{lab.Room}")).GetProperty("equipment")[0];
        equipmentVersion = item.GetProperty("version").GetString()!;
        Assert.Equal(Done, (await SendAsync(lab.Admin, HttpMethod.Delete, $"{Equipment}/{equipment}?version={Uri.EscapeDataString(equipmentVersion)}")).Status);
        Assert.Equal(["lab_equipment.created", "lab_equipment.edited", "lab_equipment.deleted"],
            (await database.ReadHistoryAsync(equipment)).Select(entry => entry.Action));
        var history = await GetAsync(lab.Admin, $"/api/v1/audit-logs?recordType=lab_equipment&search={code}");
        Assert.Equal(3, history.GetProperty("total").GetInt32());
        Assert.All(history.GetProperty("items").EnumerateArray(), row => Assert.Equal($"Máy mới ({code})", row.GetProperty("recordName").GetString()));
    }

    [Fact]
    public async Task Reported_equipment_counts_as_broken_until_the_report_is_done()
    {
        using var lab = await CreateAsync(database);
        var equipment = await lab.NewEquipmentAsync($"M-{Guid.NewGuid():N}");
        await CheckAsync(0);
        var report = Id(await SendAsync(lab.Author, HttpMethod.Post, Reports, new { equipmentId = equipment, description = "Không lên hình" }));
        Id(await SendAsync(lab.Secretary, HttpMethod.Post, Reports, new { equipmentId = equipment, description = "Mất nguồn" }));
        await CheckAsync(1);
        await HandleAsync(report, "start", new { condition = "WORKING", version = await VersionAsync(report) });
        await CheckAsync(1);
        foreach (var item in (await GetAsync(lab.Secretary, $"{Reports}?roomId={lab.Room}")).GetProperty("items").EnumerateArray().ToList())
        {
            var id = item.GetProperty("id").GetGuid();
            if (item.GetProperty("status").GetString() == "NEW")
                await HandleAsync(id, "start", new { condition = "WORKING", version = await VersionAsync(id) });
            await HandleAsync(id, "finish", new { condition = "WORKING", outcome = "Đã sửa", version = await VersionAsync(id) });
        }
        await CheckAsync(0);

        async Task HandleAsync(Guid id, string step, object body) =>
            Assert.Equal(Done, (await SendAsync(lab.Secretary, HttpMethod.Post, $"{Reports}/{id}/{step}", body)).Status);

        async Task<string> VersionAsync(Guid id) => (await GetAsync(lab.Secretary, $"{Reports}?roomId={lab.Room}")).GetProperty("items")
            .EnumerateArray().Single(item => item.GetProperty("id").GetGuid() == id).GetProperty("version").GetString()!;

        async Task CheckAsync(int broken)
        {
            Assert.Equal(broken, (await GetAsync(lab.Author, $"{Rooms}/{lab.Room}")).GetProperty("brokenCount").GetInt32());
            Assert.Equal(broken, (await GetAsync(lab.Author, $"{Rooms}?broken=true")).GetProperty("total").GetInt32());
        }
    }

    [Fact]
    public async Task Rooms_with_broken_equipment_can_be_listed_alone()
    {
        using var lab = await CreateAsync(database);
        var whole = await lab.NewRoomAsync($"{lab.Code}-B");
        await SendAsync(lab.Admin, HttpMethod.Post, $"{Rooms}/{lab.Room}/equipment",
            new { code = $"M-{Guid.NewGuid():N}", name = "Máy chiếu", quantity = 1, condition = "BROKEN" });
        var every = await GetAsync(lab.Admin, $"{Rooms}?search={lab.Code}");
        Assert.Equal([lab.Room, whole], every.GetProperty("items").EnumerateArray().Select(Id));
        var broken = await GetAsync(lab.Admin, $"{Rooms}?search={lab.Code}&broken=true");
        Assert.Equal([lab.Room], broken.GetProperty("items").EnumerateArray().Select(Id));
        Assert.Equal(1, broken.GetProperty("total").GetInt32());
        Assert.Equal(1, broken.GetProperty("counts").GetProperty("broken").GetInt32());
        Assert.Equal(HttpStatusCode.BadRequest, await StatusAsync(lab.Admin, $"{Rooms}?broken=maybe"));

        static Guid Id(System.Text.Json.JsonElement row) => row.GetProperty("id").GetGuid();
    }

    [Fact]
    public async Task An_unused_room_can_be_deleted_and_its_name_remains_in_history()
    {
        using var lab = await CreateAsync(database);
        var version = await VersionAsync(lab.Admin, $"{Rooms}/{lab.Room}");
        var equipment = await lab.NewEquipmentAsync($"E-{Guid.NewGuid():N}");
        Refused(await SendAsync(lab.Admin, HttpMethod.Delete, $"{Rooms}/{lab.Room}?version={Uri.EscapeDataString(version)}"),
            HttpStatusCode.Conflict, "Phòng đã có thiết bị hoặc lịch đặt nên không xóa được. Hãy chuyển sang ngừng dùng.");
        var item = (await GetAsync(lab.Admin, $"{Rooms}/{lab.Room}")).GetProperty("equipment")[0];
        var equipmentVersion = Uri.EscapeDataString(item.GetProperty("version").GetString()!);
        Assert.Equal(Done, (await SendAsync(lab.Admin, HttpMethod.Delete, $"{Equipment}/{equipment}?version={equipmentVersion}")).Status);
        Assert.Equal(Done, (await SendAsync(lab.Admin, HttpMethod.Delete, $"{Rooms}/{lab.Room}?version={Uri.EscapeDataString(version)}")).Status);
        Assert.Equal(HttpStatusCode.NotFound, await StatusAsync(lab.Author, $"{Rooms}/{lab.Room}"));
        var history = await GetAsync(lab.Admin, $"/api/v1/audit-logs?recordType=lab_rooms&search={lab.Code}");
        Assert.Equal(["lab_room.deleted", "lab_room.created"], history.GetProperty("items").EnumerateArray().Select(row => row.GetProperty("action").GetString()));
        Assert.Equal($"Phòng thực hành ({lab.Code})", history.GetProperty("items")[0].GetProperty("recordName").GetString());
    }
}
