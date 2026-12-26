using System.Net;
using System.Text.Json;
using Fms.Shared.Http;
using Fms.Shared.Infrastructure;
using static Fms.Api.Tests.LabScenario;
using static Fms.Api.Tests.StudentProjectScenario;
using static System.Net.HttpStatusCode;

namespace Fms.Api.Tests;

public sealed class ResultCorrectionTests(DatabaseFixture database)
{
    [Fact]
    public async Task A_correction_keeps_both_results_the_reason_and_the_old_minutes()
    {
        using var s = await StartAsync(database);
        var name = $"Dự án {Guid.NewGuid():N}";
        var path = await FinishAsync(s, s.Teacher, name);
        var oldMinutes = await MinutesAsync(path);
        var version = await s.Version(path);
        Assert.True((await GetAsync(s.Secretary, path)).GetProperty("actions").GetProperty("canCorrectResult").GetBoolean());
        Refused(await CorrectAsync(s.Secretary, path, version, "PASSED"), BadRequest, "Hãy đổi kết quả hoặc chọn biên bản mới.");
        Refused(await CorrectAsync(s.Secretary, path, version, reason: " a "), BadRequest, ReasonInput.Problem);
        Refused(await CorrectAsync(s.Secretary, path, version, "OTHER"), BadRequest, "Hãy chọn kết quả nghiệm thu.");
        Assert.Equal(BadRequest, (await CorrectAsync(s.Secretary, path, version, file: [1])).Status);

        Assert.Equal(Done, (await CorrectAsync(s.Secretary, path, version)).Status);
        Refused(await CorrectAsync(s.Secretary, path, version, "PASSED"), Conflict, Refusal.Outdated.Message);
        Assert.Equal("FAILED", (await GetAsync(s.Teacher, path)).GetProperty("state").GetString());
        Assert.Equal(oldMinutes, await MinutesAsync(path));
        var replacement = ThesisScenario.Pdf("replacement");
        Assert.Equal(Done, (await CorrectAsync(s.Secretary, path, await s.Version(path), file: replacement)).Status);
        Assert.Equal(replacement, await s.Teacher.GetByteArrayAsync(path + "/minutes", Cancel));
        Assert.True(await database.ReadAsync<bool>("SELECT EXISTS (SELECT 1 FROM files WHERE id=@id)", oldMinutes));

        var corrections = (await GetAsync(s.Teacher, path)).GetProperty("corrections").EnumerateArray().ToArray();
        Assert.Equal(["FAILED", "PASSED"], corrections.Select(correction => correction.GetProperty("before").GetString()));
        Assert.All(corrections, correction => Assert.Equal("Ghi nhầm", correction.GetProperty("reason").GetString()));
        Assert.Equal(JsonValueKind.Null, corrections[1].GetProperty("replacedMinutes").ValueKind);
        Assert.NotNull(corrections[0].GetProperty("replacedMinutes").GetProperty("name").GetString());
        string Old(int index) => $"{path}/corrections/{corrections[index].GetProperty("id").GetGuid()}/minutes";
        foreach (var reader in new[] { s.Teacher, s.Head, s.Secretary, s.Dean, s.Vice, database.Admin })
            Assert.Equal(Pdf, await reader.GetByteArrayAsync(Old(0), Cancel));
        foreach (var stranger in new[] { s.OtherHead, s.Training, database.Dean }) Assert.Equal(NotFound, await StatusAsync(stranger, Old(0)));
        Assert.Equal(NotFound, await StatusAsync(s.Teacher, Old(1)));
        var other = await s.RegisterAsync("Đề tài khác");
        Assert.Equal(NotFound, await StatusAsync(s.Teacher, Old(0).Replace(path, other, StringComparison.Ordinal)));

        await s.CheckLogAsync(path, name, ["created", "endorsed", "approved", "submitted", "finished", "corrected", "corrected"],
            ("waiting", s.ViceId), ("waiting", s.DeanId), ("approved", s.TeacherId), ("submitted", s.SecretaryId), ("finished", s.TeacherId),
            ("corrected", s.TeacherId), ("corrected", s.TeacherId));
        var history = await GetAsync(database.Admin, $"/api/v1/audit-logs?recordType=student_projects&search={Uri.EscapeDataString(name)}");
        var first = history.GetProperty("items").EnumerateArray().ElementAt(1);
        Assert.Equal("PASSED", first.GetProperty("oldValue").GetProperty("state").GetString());
        Assert.Equal("FAILED", first.GetProperty("newValue").GetProperty("state").GetString());
        Assert.Equal("Ghi nhầm", first.GetProperty("newValue").GetProperty("correctionReason").GetString());
    }

    [Fact]
    public async Task Only_a_secretary_of_the_faculty_who_does_not_supervise_corrects_a_recorded_result()
    {
        using var s = await StartAsync(database);
        var open = await s.RegisterAsync("Chưa nghiệm thu");
        Refused(await CorrectAsync(s.Secretary, open, await s.Version(open)), Conflict, "Đề tài chưa có kết quả nghiệm thu để sửa.");
        var path = await FinishAsync(s, s.Training, "Đã nghiệm thu");
        var version = await s.Version(path);
        foreach (var actor in new[] { s.Training, s.Vice, s.Dean, database.Admin })
        {
            Assert.False((await GetAsync(actor, path)).GetProperty("actions").GetProperty("canCorrectResult").GetBoolean());
            Assert.Equal(Forbidden, (await CorrectAsync(actor, path, version)).Status);
        }
        foreach (var actor in new[] { s.Teacher, database.BrowserFor("Secretary") })
            Assert.Equal(NotFound, (await CorrectAsync(actor, path, version)).Status);
        using var guest = database.CreateBrowser();
        Assert.Equal(Unauthorized, await DatabaseFixture.WriteAsync(guest, HttpMethod.Post, path + "/result-correction", new { version }));
        Assert.Equal(BadRequest, (await FormAsync(s.Secretary, path + "/result-correction", Fields(version), null, header: false)).Status);
        var supervisor = await database.ReadAsync<Guid>("SELECT supervisor_id FROM student_projects WHERE id=@id", Key(path));
        await LecturerScenario.SwitchAsync(s.Training, await database.AddAssignmentAsync(supervisor, "Secretary", s.Faculty));
        Refused(await CorrectAsync(s.Training, path, version), Forbidden, Own);
        Assert.Equal("PASSED", (await GetAsync(s.Secretary, path)).GetProperty("state").GetString());
    }

    private static async Task<string> FinishAsync(StudentProjectScenario s, HttpClient supervisor, string title)
    {
        var path = await s.RegisterAsync(title, supervisor);
        Assert.Equal(Done, (await s.Decide(s.Vice, path, "endorse")).Status);
        Assert.Equal(Done, (await s.Decide(s.Dean, path, "approve")).Status);
        Assert.Equal(Done, (await s.Upload(supervisor, path, "report")).Status);
        Assert.Equal(Done, (await s.Upload(s.Secretary, path, "result")).Status);
        return path;
    }

    private Task<Guid> MinutesAsync(string path) =>
        database.ReadAsync<Guid>("SELECT minutes_file_id FROM student_projects WHERE id=@id", Key(path));

    private static Dictionary<string, string> Fields(string version, string result = "FAILED", string reason = " Ghi nhầm ") =>
        new() { ["version"] = version, ["result"] = result, ["reason"] = reason };

    private static Task<(HttpStatusCode Status, JsonElement Body)> CorrectAsync(HttpClient browser, string path, string version,
        string result = "FAILED", string reason = " Ghi nhầm ", byte[]? file = null) =>
        FormAsync(browser, path + "/result-correction", Fields(version, result, reason), file);
}
