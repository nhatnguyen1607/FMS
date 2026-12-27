using System.Net;
using System.Text.Json;
using Fms.Shared.Http;
using Fms.Shared.Infrastructure;
using static Fms.Api.Tests.LabScenario;
using static Fms.Api.Tests.StudentProjectScenario;
using static System.Net.HttpStatusCode;

namespace Fms.Api.Tests;

public sealed class ConferenceTests(DatabaseFixture database)
{
    private const string TooLate = "Ngày tổ chức đã qua. Hãy trả lại để chọn ngày khác.";
    private const string TooEarly = "Chỉ tải kỷ yếu lên sau khi hội thảo đã được duyệt và diễn ra.";

    [Fact]
    public async Task Waiting_orders_the_current_reviewers_conferences_by_time_in_step()
    {
        using var s = await StartAsync(database, false);
        var first = await s.ConferenceAsync(days: 1);
        var second = await s.ConferenceAsync("Lập trình", 4);
        Assert.Equal(Key(second), (await GetAsync(s.Dean, Conferences)).GetProperty("items")[0].GetProperty("id").GetGuid());
        var path = Conferences + "?waiting=true";
        var page = await GetAsync(s.Dean, path);
        Assert.Equal(2, page.GetProperty("total").GetInt32());
        Assert.Equal([Key(first), Key(second)], page.GetProperty("items").EnumerateArray().Select(item => item.GetProperty("id").GetGuid()));
        Assert.All(page.GetProperty("items").EnumerateArray(), item => Assert.True(item.GetProperty("mayDecide").GetBoolean()));
        Assert.Equal(0, (await GetAsync(s.Secretary, path)).GetProperty("total").GetInt32());
        Assert.Equal(BadRequest, await StatusAsync(s.Dean, Conferences + "?waiting=no"));
    }

    [Fact]
    public async Task Plan_is_private_even_after_approval_and_proceedings_are_shared()
    {
        using var s = await StartAsync(database);
        var name = $"Khoa học {Guid.NewGuid():N}";
        var path = await s.ConferenceAsync(name);
        var first = await s.Version(path);
        using var guest = database.CreateBrowser();
        foreach (var route in new[] { Conferences, path, path + "/plan", path + "/proceedings" })
            Assert.Equal(Unauthorized, await StatusAsync(guest, route));
        foreach (var route in new[] { Conferences, path, path + "/approve", path + "/endorse", path + "/return", path + "/proceedings" })
        {
            var method = route == path ? HttpMethod.Put : HttpMethod.Post;
            Assert.Equal(Unauthorized, await DatabaseFixture.WriteAsync(guest, method, route, new { version = first }));
            Assert.Equal(BadRequest, (await SendAsync(s.Secretary, method, route, new { version = first }, false)).Status);
        }
        foreach (var route in new[] { Conferences, path, path + "/plan", path + "/proceedings" })
            Assert.Equal(Forbidden, await StatusAsync(database.Admin, route));
        HttpClient[] actors = [s.Teacher, s.Training, s.Head, s.OtherHead, s.Vice, s.Dean, s.Secretary, database.Dean];
        foreach (var actor in actors)
        {
            var visible = actor == s.Secretary || actor == s.Dean || actor == s.Vice;
            var denied = visible ? Forbidden : NotFound;
            Assert.Equal(visible ? OK : NotFound, await StatusAsync(actor, path));
            Assert.Equal(visible ? 1 : 0, (await GetAsync(actor, $"{Conferences}?facultyId={s.Faculty}")).GetProperty("total").GetInt32());
            if (actor != s.Secretary)
            {
                Assert.Equal(Forbidden, (await FormAsync(actor, Conferences, s.Plan(), Pdf)).Status);
                Assert.Equal(denied, (await FormAsync(actor, path, s.Plan(version: first), null, true)).Status);
                Assert.Equal(denied, (await s.Upload(actor, path, "proceedings")).Status);
            }
            if (actor != s.Vice) Assert.Equal(denied, (await s.Decide(actor, path, "endorse")).Status);
            if (actor != s.Dean) Assert.Equal(denied, (await s.Decide(actor, path, "approve")).Status);
            if (actor != s.Dean && actor != s.Vice) Assert.Equal(denied, (await s.Decide(actor, path, "return")).Status);
        }
        Refused(await s.Upload(s.Secretary, path, "proceedings"), Conflict, TooEarly);
        Assert.Equal(Done, (await s.Decide(s.Vice, path, "endorse")).Status);
        Refused(await FormAsync(s.Secretary, path, s.Plan(version: first), null, true), Conflict, Refusal.Outdated.Message);
        Refused(await FormAsync(s.Secretary, path, s.Plan(version: await s.Version(path)), null, true), Conflict, PastReview);
        Assert.Equal(Done, (await s.Decide(s.Dean, path, "return")).Status);
        Assert.Equal(Done, (await FormAsync(s.Secretary, path, s.Plan(name, version: await s.Version(path)), null, true)).Status);
        Assert.Equal(Pdf, await s.Dean.GetByteArrayAsync(path + "/plan", Cancel));
        Assert.Equal(Done, (await s.Decide(s.Vice, path, "endorse")).Status);
        Assert.Equal(Done, (await s.Decide(s.Dean, path, "approve")).Status);
        Assert.Equal(BadRequest, (await s.Upload(s.Secretary, path, "proceedings", file: [3])).Status);
        Assert.Equal(Done, (await s.Upload(s.Secretary, path, "proceedings")).Status);
        Assert.Equal(Done, (await s.Upload(s.Secretary, path, "proceedings", file: ThesisScenario.Pdf("second"))).Status);
        await s.CheckLogAsync(path, name, ["created", "endorsed", "returned", "edited", "endorsed", "approved", "proceedings_added", "proceedings_added"],
            ("waiting", s.ViceId), ("waiting", s.DeanId), ("returned", s.SecretaryId), ("waiting", s.ViceId),
            ("waiting", s.DeanId), ("approved", s.SecretaryId));
        foreach (var actor in actors)
        {
            var plan = actor == s.Secretary || actor == s.Dean || actor == s.Vice;
            Assert.Equal(plan ? OK : NotFound, await StatusAsync(actor, path + "/plan"));
            Assert.Equal(actor == database.Dean ? NotFound : OK, await StatusAsync(actor, path + "/proceedings"));
            if (actor == database.Dean) continue;
            using var response = await actor.GetAsync(path, Cancel);
            Assert.True(response.Headers.CacheControl?.NoStore);
            var detail = await GetAsync(actor, path);
            Assert.Equal(plan ? JsonValueKind.Object : JsonValueKind.Null, detail.GetProperty("planFile").ValueKind);
            Assert.True(detail.GetProperty("hasProceedings").GetBoolean());
            Assert.Equal(actor == s.Secretary, detail.GetProperty("actions").GetProperty("canUploadProceedings").GetBoolean());
        }
        Assert.Equal(ThesisScenario.Pdf("second"), await s.Teacher.GetByteArrayAsync(path + "/proceedings", Cancel));
        var planFile = await database.ReadAsync<Guid>("SELECT plan_file_id FROM conferences WHERE id=@id", Key(path));
        Assert.Contains(await database.ReadHistoryAsync(planFile), row => row.Action == "file.downloaded");
    }

    [Fact]
    public async Task Dates_and_names_are_checked_again_on_edit_and_at_both_decisions()
    {
        using var s = await StartAsync(database);
        Task<(HttpStatusCode Status, JsonElement Body)> Make(string name) => FormAsync(s.Secretary, Conferences, s.Plan(name), Pdf);
        Refused(await FormAsync(s.Secretary, Conferences, s.Plan(days: -1), Pdf), BadRequest, "Ngày tổ chức phải từ hôm nay trở đi.");
        Assert.Equal(BadRequest, (await FormAsync(s.Secretary, Conferences, s.Plan(), null)).Status);
        Assert.Equal(BadRequest, (await FormAsync(s.Secretary, Conferences, s.Plan(), [0])).Status);
        Assert.Equal(BadRequest, (await FormAsync(s.Secretary, Conferences, s.Plan(place: " "), Pdf)).Status);
        Assert.Equal(BadRequest, (await Make("a")).Status);
        var attempts = await Task.WhenAll(Make("Research"), Make("RESEARCH"));
        Refused(Assert.Single(attempts, item => item.Status == Conflict), Conflict, "Khoa đã có hội thảo cùng tên trong ngày này.");
        var path = $"{Conferences}/{Id(Assert.Single(attempts, item => item.Status == OK))}";
        var version = await s.Version(path);
        Refused(await FormAsync(s.Secretary, path, s.Plan(days: -1, version: version), null, true), BadRequest, "Ngày tổ chức phải từ hôm nay trở đi.");
        Assert.Equal(BadRequest, (await FormAsync(s.Secretary, path, s.Plan(version: version), [1], true)).Status);
        async Task Expire() => await database.ReadAsync<Guid>("UPDATE conferences SET held_on=held_on-1 WHERE id=@id RETURNING id", Key(path));
        await Expire();
        Refused(await s.Decide(s.Vice, path, "endorse"), Conflict, TooLate);
        Assert.Equal(Done, (await s.Decide(s.Vice, path, "return")).Status);
        var (_, another) = await s.PersonAsync("Secretary");
        Assert.Equal(Done, (await FormAsync(another, path, s.Plan(version: await s.Version(path)), ThesisScenario.Pdf("new"), true)).Status);
        Assert.Equal(ThesisScenario.Pdf("new"), await another.GetByteArrayAsync(path + "/plan", Cancel));
        Assert.Equal(Done, (await s.Decide(s.Vice, path, "endorse")).Status);
        await Expire();
        Refused(await s.Decide(s.Dean, path, "approve"), Conflict, TooLate);
        Assert.Equal(Done, (await s.Decide(s.Dean, path, "return")).Status);
    }

    [Fact]
    public async Task Missing_vice_dean_self_review_paging_and_date_filters()
    {
        using var s = await StartAsync(database, false);
        var path = await s.ConferenceAsync(days: 4);
        var second = await s.ConferenceAsync("Lập trình", 1);
        await LecturerScenario.SwitchAsync(s.Secretary, await database.AddAssignmentAsync(s.SecretaryId, "Dean", s.Faculty));
        Refused(await s.Decide(s.Secretary, path, "approve"), Forbidden, Own);
        Refused(await s.Decide(s.Secretary, path, "return"), Forbidden, Own);
        Assert.Equal(Done, (await s.Decide(s.Dean, path, "approve")).Status);
        var (_, another) = await s.PersonAsync("Secretary");
        Refused(await s.Upload(another, path, "proceedings"), Conflict, TooEarly);
        var page = await GetAsync(s.Dean, $"{Conferences}?search=Phòng&state=WAITING&pageSize=1");
        Assert.Equal(Key(second), page.GetProperty("items")[0].GetProperty("id").GetGuid());
        Assert.Equal(1, page.GetProperty("counts").GetProperty("approved").GetInt32());
        page = await GetAsync(s.Dean, Conferences + "?page=2&pageSize=1");
        Assert.Equal(Key(path), page.GetProperty("items")[0].GetProperty("id").GetGuid());
        page = await GetAsync(s.Dean, $"{Conferences}?from={s.Today:yyyy-MM-dd}&to={s.Today.AddDays(1):yyyy-MM-dd}&search=Lập");
        Assert.Equal(1, page.GetProperty("total").GetInt32());
        Assert.Equal(1, (await GetAsync(s.Teacher, Conferences)).GetProperty("total").GetInt32());
        foreach (var bad in new[] { "state=FAILED", "from=2026-12-02&to=2026-12-01", "from=x", "page=0", "facultyId=x" })
            Assert.Equal(BadRequest, await StatusAsync(s.Dean, Conferences + "?" + bad));
    }
}
