using System.Net;
using System.Text.Json;
using Fms.Shared.Http;
using Fms.Shared.Infrastructure;
using static Fms.Api.Tests.LabScenario;
using static Fms.Api.Tests.StudentProjectScenario;
using static System.Net.HttpStatusCode;

namespace Fms.Api.Tests;

public sealed class StudentProjectTests(DatabaseFixture database)
{
    [Fact]
    public async Task Role_scope_and_request_header_apply_to_every_route()
    {
        using var s = await StartAsync(database);
        var path = await s.RegisterAsync();
        using var guest = database.CreateBrowser();
        foreach (var route in new[] { Projects, Projects + "/students", Projects + "/departments", path, path + "/report", path + "/minutes" })
            Assert.Equal(Unauthorized, await StatusAsync(guest, route));
        foreach (var route in new[] { Projects, path, path + "/approve", path + "/endorse", path + "/return", path + "/report", path + "/result" })
        {
            var method = route == path ? HttpMethod.Put : HttpMethod.Post;
            Assert.Equal(Unauthorized, await DatabaseFixture.WriteAsync(guest, method, route, s.Draft()));
            Assert.Equal(BadRequest, (await SendAsync(s.Teacher, method, route, s.Draft(), false)).Status);
        }
        foreach (var route in new[] { Projects, Projects + "/students", Projects + "/departments", path, path + "/report", path + "/minutes" })
            Assert.Equal(Forbidden, await StatusAsync(database.Admin, route));
        Assert.Equal(Forbidden, (await SendAsync(database.Admin, HttpMethod.Post, Projects, s.Draft())).Status);
        var (_, colleague) = await s.PersonAsync("Lecturer");
        foreach (var actor in new[] { s.Teacher, s.Head, s.OtherHead, s.Training, s.Vice, s.Dean, s.Secretary, database.Dean, colleague })
        {
            var visible = actor != s.OtherHead && actor != s.Training && actor != database.Dean && actor != colleague;
            var register = actor != database.Dean && actor != s.Dean && actor != s.Secretary;
            var departments = actor != s.Teacher && actor != s.Training && actor != colleague;
            Assert.Equal(register ? OK : Forbidden, await StatusAsync(actor, Projects + "/students"));
            Assert.Equal(departments ? OK : Forbidden, await StatusAsync(actor, Projects + "/departments"));
            Assert.Equal(visible ? OK : NotFound, await StatusAsync(actor, path));
            var page = await GetAsync(actor, $"{Projects}?facultyId={s.Faculty}&search=Đề%20tài");
            Assert.Equal(visible ? 1 : 0, page.GetProperty("total").GetInt32());
            var denied = visible ? Forbidden : NotFound;
            if (actor != s.Teacher)
            {
                Assert.Equal(denied, (await SendAsync(actor, HttpMethod.Put, path, s.Draft())).Status);
                Assert.Equal(denied, (await s.Upload(actor, path, "report")).Status);
            }
            if (actor != s.Secretary) Assert.Equal(denied, (await s.Upload(actor, path, "result")).Status);
            if (actor != s.Vice) Assert.Equal(denied, (await s.Decide(actor, path, "endorse")).Status);
            if (actor != s.Dean) Assert.Equal(denied, (await s.Decide(actor, path, "approve")).Status);
            if (actor != s.Dean && actor != s.Vice) Assert.Equal(denied, (await s.Decide(actor, path, "return")).Status);
            Assert.Equal(register ? OK : Forbidden, (await SendAsync(actor, HttpMethod.Post, Projects, s.Draft(Guid.NewGuid().ToString()))).Status);
        }
    }

    [Fact]
    public async Task Members_must_be_distinct_and_studying_unless_retained()
    {
        using var s = await StartAsync(database);
        Task<(HttpStatusCode Status, JsonElement Body)> Save(object draft) => SendAsync(s.Teacher, HttpMethod.Post, Projects, draft);
        var second = await s.StudentAsync();
        var lead = new { studentId = s.Student, isLeader = true };
        var member = new { studentId = second, isLeader = false };
        Refused(await Save(s.Draft(days: -1)), BadRequest, "Hạn nghiệm thu phải từ hôm nay trở đi.");
        Refused(await Save(s.Draft(members: new[] { member })), BadRequest, "Nhóm cần đúng một trưởng nhóm.");
        Refused(await Save(s.Draft(members: new[] { lead, member with { isLeader = true } })), BadRequest, "Nhóm cần đúng một trưởng nhóm.");
        Refused(await Save(s.Draft(members: new[] { lead, lead })), BadRequest, "Mỗi sinh viên chỉ có một lần trong nhóm.");
        foreach (var invalid in new[] { s.Draft(" a "), s.Draft(new string('a', 301)), s.Draft(year: 1900),
            s.Draft(members: Array.Empty<object>()), s.Draft(members: Enumerable.Repeat(lead, 21)) })
            Assert.Equal(BadRequest, (await Save(invalid)).Status);
        var path = $"{Projects}/{Id(await Save(s.Draft("  Du   lieu ", members: new[] { member, lead })))}";
        Refused(await Save(s.Draft("DU LIEU")), Conflict, "Khoa đã có đề tài cùng tên trong năm học này.");
        var detail = await GetAsync(s.Teacher, path);
        Assert.Equal("Du lieu", detail.GetProperty("title").GetString());
        Assert.Equal(2, detail.GetProperty("memberCount").GetInt32());
        Assert.Equal(s.Student, detail.GetProperty("leader").GetProperty("id").GetGuid());
        Assert.True(detail.GetProperty("members")[0].GetProperty("isLeader").GetBoolean());
        await s.LeaveAsync(s.Student, "GRADUATED");
        await s.LeaveAsync(second, "EXPELLED");
        foreach (var student in new[] { second, s.Student, await s.StudentAsync(database.OtherFaculty) })
        {
            var code = await database.ReadAsync<string>("SELECT student_code FROM students WHERE id=@id", student);
            Refused(await Save(s.Draft(student: student)), Conflict, $"Nguyễn An ({code}) không còn học hoặc không thuộc Khoa.");
        }
        Assert.Empty((await GetAsync(s.Teacher, Projects + "/students")).EnumerateArray());
        Assert.Equal(Done, (await SendAsync(s.Teacher, HttpMethod.Put, path, s.Draft(version: await s.Version(path)))).Status);
        for (var i = 0; i < 21; i++) await s.StudentAsync();
        var choices = await GetAsync(s.Teacher, Projects + "/students");
        Assert.Equal(20, choices.GetArrayLength());
        Assert.Single((await GetAsync(s.Teacher, Projects + "/students?search=" + choices[0].GetProperty("code").GetString())).EnumerateArray());
    }

    [Fact]
    public async Task Filters_counts_and_due_dates_keep_the_next_decision_first()
    {
        using var s = await StartAsync(database, false);
        var late = await s.RegisterAsync("Trễ %");
        Assert.Equal(Done, (await s.Decide(s.Dean, late, "approve")).Status);
        await database.ReadAsync<Guid>("UPDATE student_projects SET due_on=due_on-1 WHERE id=@id RETURNING id", Key(late));
        var later = await s.RegisterAsync("Xa", days: 5);
        var nearer = await s.RegisterAsync("Gần", days: 2);
        var query = $"{Projects}?academicYear=2026&departmentId={s.Department}&facultyId={s.Faculty}";
        var waiting = await GetAsync(s.Dean, query + "&waiting=true");
        Assert.Equal(2, waiting.GetProperty("total").GetInt32());
        Assert.Equal([Key(later), Key(nearer)], waiting.GetProperty("items").EnumerateArray().Select(item => item.GetProperty("id").GetGuid()));
        Assert.All(waiting.GetProperty("items").EnumerateArray(), item => Assert.True(item.GetProperty("mayDecide").GetBoolean()));
        Assert.Equal(0, (await GetAsync(s.Teacher, query + "&waiting=true")).GetProperty("total").GetInt32());
        Assert.Equal(BadRequest, await StatusAsync(s.Dean, query + "&waiting=no"));
        var page = await GetAsync(s.Dean, query + "&state=WAITING&pageSize=1&page=2");
        Assert.Equal(2, page.GetProperty("total").GetInt32());
        Assert.Equal(Key(later), page.GetProperty("items")[0].GetProperty("id").GetGuid());
        Assert.Equal(1, page.GetProperty("counts").GetProperty("overdue").GetInt32());
        Assert.Contains(2026, page.GetProperty("years").EnumerateArray().Select(year => year.GetInt32()));
        Assert.Equal(Key(nearer), (await GetAsync(s.Dean, query)).GetProperty("items")[0].GetProperty("id").GetGuid());
        var code = await database.ReadAsync<string>("SELECT student_code FROM students WHERE id=@id", s.Student);
        var teacher = await database.ReadAsync<string>("SELECT full_name FROM users WHERE id=@id", s.TeacherId);
        foreach (var search in new[] { code, teacher, "Nguyễn" })
            Assert.Equal(3, (await GetAsync(s.Teacher, query + "&mine=true&search=" + search)).GetProperty("total").GetInt32());
        page = await GetAsync(s.Teacher, query + "&overdue=true&search=%25");
        Assert.True(Assert.Single(page.GetProperty("items").EnumerateArray()).GetProperty("overdue").GetBoolean());
        Assert.Equal(Done, (await s.Upload(s.Teacher, late, "report")).Status);
        var submitted = await GetAsync(s.Secretary, query + "&waiting=true");
        Assert.Equal(Key(late), Assert.Single(submitted.GetProperty("items").EnumerateArray()).GetProperty("id").GetGuid());
        Assert.False((await GetAsync(s.Teacher, late)).GetProperty("overdue").GetBoolean());
        foreach (var bad in new[] { "state=APPROVED", "page=0", "pageSize=101", "mine=yes", "departmentId=x", "academicYear=x", "overdue=no" })
            Assert.Equal(BadRequest, await StatusAsync(s.Dean, Projects + "?" + bad));
    }
}
