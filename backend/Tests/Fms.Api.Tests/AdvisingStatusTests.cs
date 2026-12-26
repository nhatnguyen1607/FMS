using System.Net;
using System.Text.Json;
using static Fms.Api.Tests.AdvisingScenario;

namespace Fms.Api.Tests;

public sealed class AdvisingStatusTests(DatabaseFixture database)
{
    [Fact]
    public async Task Only_current_students_count_and_can_receive_new_notes_but_prior_notes_can_be_corrected()
    {
        using var s = await CreateAsync(database);
        var term = await s.AddSemesterAsync("20751");
        var expelled = await s.AddStudentAsync("02");
        var graduated = await s.AddStudentAsync("03");
        var old = await s.WriteAsync(s.Form("COUNSELLING", s.Today.AddDays(-10), student: expelled));
        var current = await s.WriteAsync(s.Form("COUNSELLING", student: s.StudentId));
        await s.SqlAsync<int>("""
            UPDATE students SET study_status=CASE WHEN id=@expelled THEN 'EXPELLED' ELSE 'GRADUATED' END,
                status_decided_on=@day, status_semester_id=@term WHERE id IN (@expelled,@graduated);
            INSERT INTO student_semesters (student_id,semester_id,average_score,earned_credits,warning_level)
            SELECT id,@term,5,10,2 FROM students WHERE class_id=@class; SELECT 1
            """, ("expelled", expelled), ("graduated", graduated), ("day", s.Today), ("term", term), ("class", s.ClassId));

        var students = $"{BasePath}/students";
        Assert.Equal(HttpStatusCode.BadRequest, await StatusAsync(s.Dean, $"{students}?status=UNKNOWN"));
        foreach (var (code, id) in new[] { ("STUDYING", s.StudentId), ("EXPELLED", expelled), ("GRADUATED", graduated) })
        {
            var list = await GetAsync(s.Lecturer, $"{students}?status={code}");
            var row = Assert.Single(list.GetProperty("items").EnumerateArray());
            Assert.Equal(id, row.GetProperty("id").GetGuid());
            Assert.Equal(code, row.GetProperty("status").GetString());
            Assert.Equal(1, list.GetProperty("counts").GetProperty("students").GetInt64());
            Assert.Equal(1, list.GetProperty("counts").GetProperty("warned").GetInt64());
            var student = await GetAsync(s.Lecturer, $"{students}/{id}");
            var status = student.GetProperty("status");
            Assert.Equal(code, status.GetProperty("code").GetString());
            Assert.Equal(id == s.StudentId, student.GetProperty("actions").GetProperty("canCounsel").GetBoolean());
            Assert.Single(student.GetProperty("semesters").EnumerateArray());
            if (id == s.StudentId)
            {
                Assert.Equal(JsonValueKind.Null, status.GetProperty("semester").ValueKind);
                Assert.Equal(JsonValueKind.Null, status.GetProperty("decidedOn").ValueKind);
            }
            else
            {
                Assert.Equal(term, status.GetProperty("semester").GetProperty("id").GetGuid());
                Assert.Equal(EOfficeScenario.Date(s.Today), status.GetProperty("decidedOn").GetString());
            }
        }
        var dean = await GetAsync(s.Dean, $"{students}/{s.StudentId}");
        Assert.False(dean.GetProperty("actions").GetProperty("canCounsel").GetBoolean());
        foreach (var suffix in new[] { "", "?status=" })
            Assert.Equal(1, (await GetAsync(s.Dean, students + suffix)).GetProperty("total").GetInt64());
        Assert.Equal(3, (await GetAsync(s.Dean, students + "?status=ALL")).GetProperty("total").GetInt64());
        var path = $"{BasePath}/classes/{s.ClassId}";
        var picker = await GetAsync(s.Lecturer, path + "/students");
        Assert.Equal(s.StudentId, Assert.Single(picker.EnumerateArray()).GetProperty("id").GetGuid());
        var detail = await GetAsync(s.Lecturer, $"{path}?semesterId={term}");
        Assert.Equal(1, detail.GetProperty("studentCount").GetInt64());
        Assert.Equal(1, detail.GetProperty("warnings").GetProperty("warned").GetInt64());
        Assert.Equal(0, detail.GetProperty("counselled").GetInt64());

        var form = s.Form("COUNSELLING", content: "Điều chỉnh", student: expelled);
        var oldPath = $"{Entries}/{old}";
        form["version"] = await LabScenario.VersionAsync(s.Lecturer, oldPath);
        Assert.Equal(HttpStatusCode.NoContent, (await EOfficeScenario.SendAsync(s.Lecturer, HttpMethod.Put, oldPath, form)).Status);
        Assert.Equal("Điều chỉnh", (await GetAsync(s.Lecturer, oldPath)).GetProperty("content").GetString());
        var currentPath = $"{Entries}/{current}";
        foreach (var id in new[] { expelled, graduated })
        {
            var input = s.Form("COUNSELLING", student: id);
            var refusal = await EOfficeScenario.SendAsync(s.Lecturer, HttpMethod.Post, Entries, input);
            Assert.Equal(HttpStatusCode.BadRequest, refusal.Status);
            Assert.Equal("Sinh viên này đã tốt nghiệp hoặc bị buộc thôi học, không ghi tư vấn mới.",
                refusal.Body!.Value.GetProperty("detail").GetString());
            input["version"] = await LabScenario.VersionAsync(s.Lecturer, currentPath);
            Assert.Equal(HttpStatusCode.BadRequest, (await EOfficeScenario.SendAsync(s.Lecturer, HttpMethod.Put, currentPath, input)).Status);
        }
    }
}
