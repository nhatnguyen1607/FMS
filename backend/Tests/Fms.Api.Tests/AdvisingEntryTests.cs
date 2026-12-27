using System.IO.Compression;
using System.Net;
using System.Text.Json;
using static Fms.Api.Tests.AdvisingScenario;
using static Fms.Api.Tests.EOfficeScenario;

namespace Fms.Api.Tests;

public sealed class AdvisingEntryTests(DatabaseFixture database)
{
    [Fact]
    public async Task Invalid_forms_and_files_are_refused_before_creation()
    {
        using var s = await AdvisingScenario.CreateAsync(database);
        var future = await SendAsync(s.Lecturer, HttpMethod.Post, Entries, s.Form(day: s.Today.AddDays(1)));
        Assert.Equal(HttpStatusCode.BadRequest, future.Status);
        Assert.Equal("Ngày ghi nhận không được sau hôm nay.", future.Body!.Value.GetProperty("detail").GetString());
        Assert.Equal(HttpStatusCode.BadRequest, (await SendAsync(s.Lecturer, HttpMethod.Post, Entries, s.Form(), [1, 2])).Status);
        foreach (var form in new[] { s.Form(student: s.StudentId), s.Form("COUNSELLING"),
            s.Form("INVALID"), s.Form(content: "A"), s.Form("COUNSELLING", student: Guid.NewGuid()) })
            Assert.Equal(HttpStatusCode.BadRequest, (await SendAsync(s.Lecturer, HttpMethod.Post, Entries, form)).Status);
    }

    private static bool CanSeeResults(JsonElement entry) =>
        entry.GetProperty("actions").GetProperty("canSeeResults").GetBoolean();

    [Fact]
    public async Task Edits_preserve_the_student_who_left_and_rebuild_complete_versions_from_changed_fields()
    {
        using var s = await AdvisingScenario.CreateAsync(database);
        var form = s.Form("COUNSELLING", student: s.StudentId);
        var id = await s.WriteAsync(form, ThesisScenario.Pdf());
        var path = $"{Entries}/{id}";
        var original = await AdvisingScenario.GetAsync(s.Lecturer, path);
        Assert.Equal(JsonValueKind.Null, original.GetProperty("updatedAt").ValueKind);
        form["version"] = original.GetProperty("version").GetString()!;
        Assert.True(CanSeeResults(original));
        await s.SqlAsync<int>("UPDATE students SET class_id=@class WHERE id=@student; SELECT 1",
            ("class", s.EmptyClass), ("student", s.StudentId));
        Assert.False(CanSeeResults(await AdvisingScenario.GetAsync(s.Lecturer, path)));
        Assert.True(CanSeeResults(await AdvisingScenario.GetAsync(s.Dean, path)));
        Assert.False(CanSeeResults(await AdvisingScenario.GetAsync(s.Head, path)));
        foreach (var (field, value) in new[]
        {
            ("classId", s.EmptyClass.ToString()), ("kind", "CLASS_MEETING"), ("studentId", Guid.NewGuid().ToString()),
            ("heldOn", Date(s.Today.AddDays(1))), ("followUp", "x"), ("followUp", new string('x', 2001)),
            ("content", new string('a', 5001)), ("heldOn", "2026-02-30"), ("studentId", "")
        })
        {
            var invalid = new Dictionary<string, string>(form) { [field] = value };
            var refused = await SendAsync(s.Lecturer, HttpMethod.Put, path, invalid);
            Assert.Equal(HttpStatusCode.BadRequest, refused.Status);
            if (field == "studentId" && value.Length > 0)
                Assert.Equal("Sinh viên này không thuộc lớp.", refused.Body!.Value.GetProperty("detail").GetString());
        }
        Assert.Equal(HttpStatusCode.BadRequest, (await SendAsync(s.Lecturer, HttpMethod.Put, path, form, [1, 2, 3])).Status);
        Assert.Single(await database.ReadHistoryAsync(id));
        form["followUp"] = "Hẹn lại";
        Assert.Equal(Done, (await SendAsync(s.Lecturer, HttpMethod.Put, path, form)).Status);
        var edit = (await database.ReadHistoryAsync(id)).Last();
        Assert.Equal("followUp", Assert.Single(edit.Old!.Value.EnumerateObject()).Name);
        Assert.Equal("followUp", Assert.Single(edit.New!.Value.EnumerateObject()).Name);
        form["version"] = await LabScenario.VersionAsync(s.Lecturer, path);
        form["studentId"] = (await s.AddStudentAsync("02")).ToString();
        form["content"] = "Ghi nhận bổ sung";
        form["heldOn"] = Date(s.Today.AddDays(-2));
        var replacement = ThesisScenario.Pdf("replacement");
        Assert.Equal(Done, (await SendAsync(s.Lecturer, HttpMethod.Put, path, form, replacement)).Status);
        Assert.Equal(replacement, await s.Lecturer.GetByteArrayAsync(path + "/file", AdvisingScenario.Cancel));
        form["version"] = await LabScenario.VersionAsync(s.Lecturer, path);
        form["removeFile"] = "true";
        Assert.Equal(HttpStatusCode.BadRequest, (await SendAsync(s.Lecturer, HttpMethod.Put, path, form, replacement)).Status);
        Assert.Equal(Done, (await SendAsync(s.Lecturer, HttpMethod.Put, path, form)).Status);
        Assert.Equal(HttpStatusCode.NotFound, await AdvisingScenario.StatusAsync(s.Lecturer, path + "/file"));
        var saved = await AdvisingScenario.GetAsync(s.Dean, path);
        Assert.False(saved.GetProperty("hasFile").GetBoolean());
        var versions = saved.GetProperty("versions");
        Assert.Equal(3, versions.GetArrayLength());
        Assert.Equal("Ghi nhận bổ sung", versions[0].GetProperty("content").GetString());
        Assert.Equal("Hẹn lại", versions[1].GetProperty("followUp").GetString());
        Assert.Equal(JsonValueKind.Null, versions[2].GetProperty("followUp").ValueKind);
        Assert.Equal(Date(s.Today), versions[2].GetProperty("heldOn").GetString());
        Assert.Equal(s.StudentId, versions[2].GetProperty("student").GetProperty("id").GetGuid());
        Assert.Equal("Minh chứng.pdf", versions[2].GetProperty("fileName").GetString());
        var history = await AdvisingScenario.GetAsync(database.Admin, $"/api/v1/audit-logs?recordType=advising_entries&search={s.Code}");
        Assert.Equal(4, history.GetProperty("items").GetArrayLength());
        Assert.All(history.GetProperty("items").EnumerateArray(), row =>
        {
            Assert.True(row.GetProperty("valuesHidden").GetBoolean());
            Assert.Equal(JsonValueKind.Null, row.GetProperty("oldValue").ValueKind);
            Assert.Equal(JsonValueKind.Null, row.GetProperty("newValue").ValueKind);
            Assert.Equal($"Tư vấn học tập, lớp {s.Code}, {s.Today.AddDays(-2):dd/MM/yyyy}", row.GetProperty("recordName").GetString());
        });
    }

    [Fact]
    public async Task Concurrent_edits_preserve_versions_and_an_adviser_change_precedes_the_version_check()
    {
        using var s = await AdvisingScenario.CreateAsync(database);
        var id = await s.WriteAsync(pdf: ThesisScenario.Pdf());
        var path = $"{Entries}/{id}";
        var original = await AdvisingScenario.GetAsync(s.Lecturer, path);
        var noChange = s.Form();
        noChange["version"] = original.GetProperty("version").GetString()!;
        Assert.Equal(Done, (await SendAsync(s.Lecturer, HttpMethod.Put, path, noChange)).Status);
        Assert.Single(await database.ReadHistoryAsync(id));
        var first = s.Form(content: "Nội dung lần một");
        first["version"] = noChange["version"];
        var second = s.Form(content: "Nội dung lần hai");
        second["version"] = noChange["version"];
        var statuses = await Task.WhenAll(SendAsync(s.Lecturer, HttpMethod.Put, path, first),
            SendAsync(s.Lecturer, HttpMethod.Put, path, second));
        Assert.Contains(statuses, row => row.Status == Done);
        Assert.Contains(statuses, row => row.Status == HttpStatusCode.Conflict);
        Assert.Equal("Ghi nhận", (await AdvisingScenario.GetAsync(s.Lecturer, path)).GetProperty("versions")[0].GetProperty("content").GetString());
        await s.SqlAsync<int>("""
            DELETE FROM class_advisers WHERE class_id=@class AND lecturer_id=@writer;
            UPDATE class_advisers SET starts_on=starts_on-1 WHERE class_id=@class AND ends_on IS NULL;
            SELECT 1
            """, ("class", s.ClassId), ("writer", s.AdviserId));
        Assert.Equal(HttpStatusCode.NotFound, (await SendAsync(s.Lecturer, HttpMethod.Put, path, first)).Status);
        Assert.Equal(HttpStatusCode.Forbidden, (await SendAsync(s.Future, HttpMethod.Put, path, first)).Status);
        Assert.False((await AdvisingScenario.GetAsync(s.Future, path)).GetProperty("actions").GetProperty("canEdit").GetBoolean());
    }

    [Fact]
    public async Task Notebook_filters_pdf_and_export_are_scoped_and_general_history_hides_text_and_file_names()
    {
        using var s = await AdvisingScenario.CreateAsync(database);
        var id = await s.WriteAsync(s.Form(content: "Nội dung riêng của buổi họp"), ThesisScenario.Pdf());
        var path = $"{Entries}/{id}";
        using var pdf = await s.Dean.GetAsync(path + "/file", AdvisingScenario.Cancel);
        Assert.Equal(HttpStatusCode.OK, pdf.StatusCode);
        Assert.Equal("application/pdf", pdf.Content.Headers.ContentType?.MediaType);
        Assert.Equal(HttpStatusCode.NotFound, await AdvisingScenario.StatusAsync(s.Past, path + "/file"));
        var history = await AdvisingScenario.GetAsync(database.Admin, $"/api/v1/audit-logs?recordType=advising_entries&search={s.Code}");
        var row = Assert.Single(history.GetProperty("items").EnumerateArray());
        Assert.True(row.GetProperty("valuesHidden").GetBoolean());
        Assert.DoesNotContain("Nội dung riêng", row.GetRawText());
        var downloads = await AdvisingScenario.GetAsync(database.Admin, $"/api/v1/audit-logs?recordType=files&search={s.Code}");
        Assert.Empty(downloads.GetProperty("items").EnumerateArray());
        downloads = await AdvisingScenario.GetAsync(database.Admin, "/api/v1/audit-logs?recordType=files&pageSize=100");
        var download = Assert.Single(downloads.GetProperty("items").EnumerateArray(), item => item.GetProperty("recordId").GetGuid() == id);
        Assert.Empty(download.GetProperty("names").EnumerateObject());
        Assert.DoesNotContain(".pdf", downloads.GetRawText(), StringComparison.OrdinalIgnoreCase);
        var yesterday = s.Today.AddDays(-1);
        var counselling = await s.WriteAsync(s.Form("COUNSELLING", yesterday, student: s.StudentId));
        var page = await AdvisingScenario.GetAsync(s.Dean, $"{Entries}?facultyId={s.Faculty}&search={s.Code}&pageSize=1&page=2");
        Assert.Equal(2, page.GetProperty("total").GetInt64());
        Assert.Equal(counselling, Assert.Single(page.GetProperty("items").EnumerateArray()).GetProperty("id").GetGuid());
        var student = await AdvisingScenario.GetAsync(s.Dean,
            $"{Entries}?studentId={s.StudentId}&from={Date(yesterday)}&to={Date(yesterday)}");
        Assert.Equal(counselling, Assert.Single(student.GetProperty("items").EnumerateArray()).GetProperty("id").GetGuid());
        var filtered = await AdvisingScenario.GetAsync(s.Dean, $"{Entries}?classId={s.ClassId}&kind=CLASS_MEETING&pageSize=1");
        Assert.Equal(id, filtered.GetProperty("items")[0].GetProperty("id").GetGuid());
        Assert.Equal(1, filtered.GetProperty("counts").GetProperty("counselling").GetInt64());
        foreach (var browser in new[] { s.Dean, s.Secretary })
        {
            using var response = await browser.GetAsync($"{Entries}/export?classId={s.ClassId}&kind=CLASS_MEETING", AdvisingScenario.Cancel);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            using var workbook = new ZipArchive(await response.Content.ReadAsStreamAsync(AdvisingScenario.Cancel));
            using var sheet = new StreamReader(workbook.GetEntry("xl/worksheets/sheet1.xml")!.Open());
            var xml = await sheet.ReadToEndAsync(AdvisingScenario.Cancel);
            Assert.Contains("Nội dung riêng", xml);
            Assert.DoesNotContain("Minh chứng.pdf", xml);
            Assert.DoesNotContain("Cảnh báo", xml);
            Assert.DoesNotContain("Tư vấn học tập", xml);
        }
        foreach (var closed in new[] { Entries, path, path + "/file", $"{Entries}/export" })
            Assert.Equal(HttpStatusCode.Forbidden, await AdvisingScenario.StatusAsync(database.Admin, closed));
        var notes = await ExportWorkbook.OpenAsync(s.Dean, $"{Entries}/export?kind=COUNSELLING", "so-tay-co-van.xlsx", "Sổ tay cố vấn", 9);
        Assert.Equal(2, notes.Rows.Length);
        var exported = notes.Rows[1];
        Assert.Contains("Tư vấn học tập", exported);
        Assert.Contains($"{s.Code[..15]}01", exported);
        Assert.Contains("Không", exported);
    }
}
