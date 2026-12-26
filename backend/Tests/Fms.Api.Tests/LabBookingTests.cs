using System.Net;
using System.Text.Json;
using static Fms.Api.Tests.LabScenario;

namespace Fms.Api.Tests;

public sealed class LabBookingTests(DatabaseFixture database)
{
    [Fact]
    public async Task Waiting_bookings_use_creation_time_instead_of_the_date_of_use()
    {
        using var lab = await CreateAsync(database);
        var first = await lab.BookAsync(draft: lab.Draft(lab.Today.AddDays(3)));
        var second = await lab.BookAsync();
        var page = await GetAsync(lab.Secretary, Bookings + "?waiting=true");
        Assert.Equal(2, page.GetProperty("total").GetInt32());
        Assert.Equal([first, second], page.GetProperty("items").EnumerateArray().Select(row => row.GetProperty("id").GetGuid()));
        Assert.Equal(second, (await GetAsync(lab.Secretary, Bookings)).GetProperty("items")[0].GetProperty("id").GetGuid());
    }

    [Fact]
    public async Task Booking_visibility_role_actions_paging_and_messages_follow_the_active_assignment()
    {
        using var lab = await CreateAsync(database);
        var (_, head) = await lab.PersonAsync("DepartmentHead", department: lab.Department);
        var (_, otherHead) = await lab.PersonAsync("DepartmentHead", department: await database.CreateDepartmentAsync(lab.Faculty));
        var (_, colleague) = await lab.PersonAsync("Lecturer", membership: lab.Department);
        var (_, dean) = await lab.PersonAsync("Dean");
        var (_, otherFaculty) = await lab.PersonAsync("ViceDean", faculty: database.OtherFaculty, portfolio: "facilities");
        var (_, otherPortfolio) = await lab.PersonAsync("ViceDean", portfolio: "research");

        var id = await lab.BookAsync();
        var path = $"{Bookings}/{id}";
        var version = await VersionAsync(lab.Author, path);
        Assert.Equal(HttpStatusCode.NotFound, await StatusAsync(otherHead, path));
        Assert.Equal(HttpStatusCode.NotFound, await StatusAsync(colleague, path));
        Assert.Equal(HttpStatusCode.NotFound, await StatusAsync(otherFaculty, path));
        Assert.Equal(HttpStatusCode.Forbidden, await StatusAsync(otherPortfolio, path));
        foreach (var reader in new[] { head, lab.Author, lab.Secretary, lab.Vice, dean, lab.Admin })
            Assert.Equal(HttpStatusCode.OK, await StatusAsync(reader, path));
        Assert.Equal(HttpStatusCode.Forbidden, (await SendAsync(head, HttpMethod.Put, path, lab.Draft())).Status);
        Assert.Equal(HttpStatusCode.Forbidden, (await SendAsync(dean, HttpMethod.Post, $"{path}/approve", new { version })).Status);
        Assert.Equal(HttpStatusCode.Forbidden, (await SendAsync(lab.Author, HttpMethod.Post, $"{path}/approve", new { version })).Status);
        Assert.Equal(HttpStatusCode.NotFound, (await SendAsync(otherFaculty, HttpMethod.Post, $"{path}/approve", new { version })).Status);
        Assert.Equal(HttpStatusCode.Forbidden, (await SendAsync(otherPortfolio, HttpMethod.Post, $"{path}/approve", new { version })).Status);
        Assert.Equal(lab.Department, (await GetAsync(head, path)).GetProperty("department").GetProperty("id").GetGuid());

        Assert.Equal(["lab_booking.waiting"], await RequestWorkflowTests.KindsAsync(lab.Vice, id));
        Assert.Empty(await RequestWorkflowTests.KindsAsync(lab.Author, id));
        Assert.Equal(HttpStatusCode.OK, (await SendAsync(lab.Secretary, HttpMethod.Put, path, lab.Draft(purpose: "Thực hành mới", version: version))).Status);
        Assert.Equal(HttpStatusCode.Conflict, await lab.DecideAsync(id, version: version));
        Assert.Equal(["lab_booking.edited"], await RequestWorkflowTests.KindsAsync(lab.Author, id));
        Assert.Contains("lab_booking.edited", await RequestWorkflowTests.KindsAsync(lab.Vice, id));

        var self = await lab.BookAsync(lab.Secretary, lab.Draft(lab.Today.AddDays(3)));
        var selfVersion = await VersionAsync(lab.Secretary, $"{Bookings}/{self}");
        Assert.Equal(JsonValueKind.Null, (await GetAsync(lab.Secretary, $"{Bookings}/{self}")).GetProperty("department").ValueKind);
        Refused(await SendAsync(lab.Secretary, HttpMethod.Post, $"{Bookings}/{self}/approve", new { version = selfVersion }),
            HttpStatusCode.Forbidden, "Bạn là người đặt nên người khác phải duyệt.");
        Refused(await SendAsync(lab.Secretary, HttpMethod.Post, $"{Bookings}/{self}/reject", new { version = selfVersion, reason = "Tự từ chối" }),
            HttpStatusCode.Forbidden, "Bạn là người đặt nên người khác phải duyệt.");
        var later = await lab.BookAsync(head, lab.Draft(lab.Today.AddDays(2)));
        string filter = $"{Bookings}?facultyId={lab.Faculty}&roomId={lab.Room}&search=Thực&status=PENDING&waiting=true&pageSize=1";
        var page = await GetAsync(lab.Secretary, filter);
        Assert.Equal(2, page.GetProperty("total").GetInt32());
        Assert.Equal(3, page.GetProperty("counts").GetProperty("pending").GetInt32());
        Assert.Equal(2, page.GetProperty("counts").GetProperty("waiting").GetInt32());
        Assert.Equal(id, page.GetProperty("items")[0].GetProperty("id").GetGuid());
        page = await GetAsync(lab.Secretary, filter + "&page=2");
        Assert.Equal(later, page.GetProperty("items")[0].GetProperty("id").GetGuid());
        Assert.Equal(1, (await GetAsync(head, $"{Bookings}?mine=true&departmentId={lab.Department}")).GetProperty("total").GetInt32());
        Assert.Equal(1, (await GetAsync(lab.Author, $"{Bookings}?from={lab.Today.AddDays(1):yyyy-MM-dd}&to={lab.Today.AddDays(1):yyyy-MM-dd}"))
            .GetProperty("total").GetInt32());

        Assert.Equal(Done, await lab.DecideAsync(id, actor: lab.Vice));
        Assert.Equal(HttpStatusCode.Conflict, (await SendAsync(lab.Author, HttpMethod.Put, path,
            lab.Draft(version: await VersionAsync(lab.Author, path)))).Status);
        Assert.Equal(HttpStatusCode.BadRequest, await lab.DecideAsync(later, "reject", reason: "x"));
        Assert.Equal(Done, await lab.DecideAsync(later, "reject", reason: "Phòng đang bảo trì"));
        Assert.Equal(Done, await lab.DecideAsync(id, "cancel", lab.Secretary));
        Assert.Contains("lab_booking.approved", await RequestWorkflowTests.KindsAsync(lab.Author, id));
        Assert.Contains("lab_booking.cancelled", await RequestWorkflowTests.KindsAsync(lab.Author, id));
        Assert.Contains("lab_booking.cancelled", await RequestWorkflowTests.KindsAsync(lab.Vice, id));
        Assert.Contains("lab_booking.rejected", await RequestWorkflowTests.KindsAsync(head, later));

        var history = await GetAsync(lab.Admin, $"/api/v1/audit-logs?recordType=lab_bookings&search={lab.Code}");
        Assert.Contains(history.GetProperty("items").EnumerateArray(), row => row.GetProperty("recordName").GetString() ==
            $"Phòng thực hành ({lab.Code}), {lab.Today.AddDays(1):dd/MM/yyyy}, tiết 4–6");
        Assert.Equal(["lab_booking.created", "lab_booking.edited", "lab_booking.approved", "lab_booking.cancelled"],
            (await database.ReadHistoryAsync(id)).Select(entry => entry.Action));
    }

    [Fact]
    public async Task Booking_refusals_leave_the_original_facts_and_versions()
    {
        using var lab = await CreateAsync(database, approvers: false);
        var (_, withoutDepartment) = await lab.PersonAsync("Lecturer");
        Refused(await SendAsync(withoutDepartment, HttpMethod.Post, Bookings, lab.Draft()), HttpStatusCode.Conflict,
            "Bạn chưa có Bộ môn. Dữ liệu này do Trường gửi.");
        Refused(await SendAsync(lab.Author, HttpMethod.Post, Bookings, lab.Draft()), HttpStatusCode.Conflict,
            "Khoa chưa có người duyệt lịch phòng Lab. Admin IT cần cấp vai trò Giáo vụ Khoa hoặc Phó Trưởng khoa mảng Cơ sở vật chất.");
        var (secretaryId, secretary) = await lab.PersonAsync("Secretary");
        Assert.Equal(HttpStatusCode.Conflict, (await SendAsync(secretary, HttpMethod.Post, Bookings, lab.Draft())).Status);
        await database.ReadAsync<Guid>("UPDATE users SET status='BLOCKED' WHERE id=@id RETURNING id", secretaryId);
        Assert.Equal(HttpStatusCode.Conflict, (await SendAsync(lab.Author, HttpMethod.Post, Bookings, lab.Draft())).Status);
        var (_, vice) = await lab.PersonAsync("ViceDean", portfolio: "facilities");
        Refused(await SendAsync(lab.Author, HttpMethod.Post, Bookings, lab.Draft(lab.Today.AddDays(-1))), HttpStatusCode.BadRequest,
            "Ngày sử dụng phải từ hôm nay trở đi.");
        Refused(await SendAsync(lab.Author, HttpMethod.Post, Bookings, lab.Draft(peopleCount: 31)), HttpStatusCode.BadRequest, "Phòng chỉ có 30 chỗ.");
        Assert.Equal(HttpStatusCode.BadRequest, (await SendAsync(lab.Author, HttpMethod.Post, Bookings, lab.Draft(first: 0))).Status);
        Assert.Equal(HttpStatusCode.BadRequest, (await SendAsync(lab.Author, HttpMethod.Post, Bookings, lab.Draft(first: 7, last: 6))).Status);
        Assert.Equal(HttpStatusCode.BadRequest, (await SendAsync(lab.Author, HttpMethod.Post, Bookings, lab.Draft(purpose: " "))).Status);
        var stopped = await lab.NewRoomAsync("Stopped-" + lab.Code, false);
        Refused(await SendAsync(lab.Author, HttpMethod.Post, Bookings, lab.Draft(room: stopped)), HttpStatusCode.Conflict, "Phòng này đang ngừng dùng.");
        var id = await lab.BookAsync();
        await database.ReadAsync<Guid>("UPDATE lab_bookings SET used_on=used_on-3 WHERE id=@id RETURNING id", id);
        var version = await VersionAsync(lab.Author, $"{Bookings}/{id}");
        Assert.Contains("Ngày sử dụng đã qua.", (await GetAsync(vice, $"{Bookings}/{id}")).GetProperty("warnings").ToString());
        Refused(await SendAsync(vice, HttpMethod.Post, $"{Bookings}/{id}/approve", new { version }), HttpStatusCode.Conflict,
            "Ngày sử dụng đã qua.");
        Assert.Equal(HttpStatusCode.Conflict, await lab.DecideAsync(id, "cancel", lab.Author, version));
        Assert.Equal(Done, await lab.DecideAsync(id, "reject", vice, version, "Kiểm tra lịch"));
        Assert.Single(await database.ReadHistoryAsync(id), row => row.Action == "lab_booking.rejected");
    }

    [Fact]
    public async Task An_edit_may_change_the_room_inside_the_faculty_and_records_only_what_changed()
    {
        using var lab = await CreateAsync(database);
        var id = await lab.BookAsync();
        var path = $"{Bookings}/{id}";
        var other = await lab.NewRoomAsync("Other-" + lab.Code);
        Assert.Equal(HttpStatusCode.OK, (await SendAsync(lab.Author, HttpMethod.Put, path,
            lab.Draft(room: other, version: await VersionAsync(lab.Author, path)))).Status);
        Assert.Equal(other, (await GetAsync(lab.Author, path)).GetProperty("room").GetProperty("id").GetGuid());
        Assert.DoesNotContain("lab_booking.edited", await RequestWorkflowTests.KindsAsync(lab.Author, id));
        var history = await GetAsync(lab.Admin, $"/api/v1/audit-logs?recordType=lab_bookings&search=Other-{lab.Code}");
        var edit = history.GetProperty("items").EnumerateArray().First(row => row.GetProperty("action").GetString() == "lab_booking.edited");
        var (before, after) = (edit.GetProperty("oldValue"), edit.GetProperty("newValue"));
        Assert.Equal(["roomId"], after.EnumerateObject()
            .Where(field => field.Value.ToString() != before.GetProperty(field.Name).ToString()).Select(field => field.Name));

        var foreign = Id(await SendAsync(lab.Admin, HttpMethod.Post, Rooms,
            new { facultyId = database.OtherFaculty, code = "Foreign-" + lab.Code, name = "Phòng Khoa khác", capacity = 30, inUse = true }));
        Assert.Equal(HttpStatusCode.NotFound, (await SendAsync(lab.Author, HttpMethod.Put, path,
            lab.Draft(room: foreign, version: await VersionAsync(lab.Author, path)))).Status);
    }
}
