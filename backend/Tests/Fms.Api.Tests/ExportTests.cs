using System.Globalization;
using System.IO.Compression;
using System.Net;
using System.Text.Json;
using System.Xml.Linq;
using Fms.Shared.Infrastructure;
using static Fms.Api.Tests.ThesisScenario;

namespace Fms.Api.Tests;

public sealed class ExportTests(DatabaseFixture database)
{
    private const string Lecturers = "/api/v1/lecturers";
    private const string Workloads = "/api/v1/workloads";
    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    [Fact]
    public void Column_letters_continue_after_Z_and_ZZ()
    {
        var headers = Enumerable.Repeat("Cột", 703).ToArray();
        using var stream = new MemoryStream(ExcelWorkbook.Write("Sheet", headers, []));
        using var archive = new ZipArchive(stream);
        using var part = archive.GetEntry("xl/worksheets/sheet1.xml")!.Open();
        var sheet = XDocument.Load(part);
        var cells = sheet.Descendants(sheet.Root!.Name.Namespace + "c").Select(cell => (string?)cell.Attribute("r")).ToArray();
        Assert.Equal(["Z1", "AA1", "AB1"], cells[25..28]);
        Assert.Equal(["ZZ1", "AAA1"], cells[701..]);
    }

    [Theory]
    [InlineData(Lecturers, "?search=no-matching-lecturers", "Dean", "Secretary")]
    [InlineData("/api/v1/teaching-plans/00000000-0000-0000-0000-000000000001", "", "Dean", "Secretary")]
    [InlineData(ThesesPath, "?search=no-matching-theses", "Dean", "Secretary")]
    [InlineData(ResearchScenario.OutputsPath, "?search=no-matching-outputs", "Dean")]
    [InlineData(SyllabusScenario.SyllabusesPath, "?search=no-matching-courses", "Secretary")]
    [InlineData(Workloads, "?academicYear=2026&search=no-matching-workloads", "Dean")]
    public async Task Only_the_allowed_active_roles_can_export(string path, string query, params string[] allowed)
    {
        RequireDatabase();
        using var anonymous = database.CreateBrowser();
        using var unsigned = await anonymous.GetAsync($"{path}/export{query}", Cancel);
        Assert.Equal(HttpStatusCode.Unauthorized, unsigned.StatusCode);
        foreach (var role in new[] { "Admin", "Dean", "ViceDean", "DepartmentHead", "Lecturer", "Secretary" })
        {
            using var answer = await database.BrowserFor(role).GetAsync($"{path}/export{query}", Cancel);
            var permitted = path.Contains("teaching-plans", StringComparison.Ordinal) ? HttpStatusCode.NotFound : HttpStatusCode.OK;
            Assert.Equal(allowed.Contains(role) ? permitted : HttpStatusCode.Forbidden, answer.StatusCode);
        }
        using var research = database.SignIn(await database.CreateAccountAsync($"export-{Guid.NewGuid():N}", "ViceDean", portfolio: "research"));
        using var refused = await research.GetAsync($"{path}/export{query}", Cancel);
        Assert.Equal(HttpStatusCode.Forbidden, refused.StatusCode);
    }

    [Theory]
    [InlineData(Lecturers + "/export?search=none-here", "giang-vien.xlsx", "Giảng viên",
        "Mã cán bộ|Họ và tên|Email|Khoa|Bộ môn|Học hàm|Học vị|Vai trò")]
    [InlineData(ThesesPath + "/export?search=none-here", "khoa-luan.xlsx", "Khóa luận",
        "Học kỳ|Mã sinh viên|Sinh viên|Tên đề tài|Khoa|Bộ môn|Giảng viên hướng dẫn|Mốc hiện tại|Hạn|Trễ hạn|Tỷ lệ trùng lặp (%)|Điểm tổng kết|Kết quả")]
    [InlineData(ResearchScenario.OutputsPath + "/export?search=none-here", "nghien-cuu.xlsx", "Nghiên cứu",
        "Năm học|Loại công trình|Tên công trình|DOI hoặc mã số|ISSN/ISBN|Người kê khai|Tác giả trong Khoa|Tổng số tác giả|Ngày kê khai|Trạng thái")]
    [InlineData(Workloads + "/export?academicYear=2026&search=none-here", "gio-ca-nam-2026.xlsx", "Giờ cả năm",
        "Mã cán bộ|Họ và tên|Bộ môn|Định mức giảng dạy|Giảm trừ|Giờ giảng dạy|Giờ khóa luận|Giờ còn thiếu|Giờ vượt|Định mức nghiên cứu|Giờ nghiên cứu|Tình trạng")]
    public async Task The_first_row_names_the_columns(string path, string file, string sheet, string headers)
    {
        RequireDatabase();
        var expected = headers.Split('|');
        var workbook = await ExportWorkbook.OpenAsync(database.BrowserFor("Dean"), path, file, sheet, expected.Length);
        Assert.Equal(expected, Assert.Single(workbook.Rows));
    }

    [Fact]
    public async Task Teaching_export_leaves_out_a_reason_that_no_longer_applies()
    {
        var scenario = await TeachingScenario.CreateAsync(database);
        await scenario.SubmitOneSectionAsync();
        await using var reason = database.Source.CreateCommand("""
            UPDATE teaching_assignments SET overload_reason='Lý do cũ'
            WHERE section_id IN (SELECT id FROM course_sections WHERE plan_id=@plan)
            """);
        reason.Parameters.AddWithValue("plan", scenario.Plan);
        Assert.Equal(1, await reason.ExecuteNonQueryAsync(Cancel));
        var workbook = await ExportWorkbook.OpenAsync(scenario.Dean, $"{TeachingScenario.PlansPath}/{scenario.Plan}/export",
            "phan-cong-20261.xlsx", "Phân công", 11);
        Assert.Equal("", Assert.Single(workbook.Rows.Skip(1))[10]);
    }

    [Fact]
    public async Task Lecturer_export_keeps_filtered_scope_and_writes_spaced_formula_like_text_safely()
    {
        var scenario = await CreateAsync(database);
        var code = $"excel-{Guid.NewGuid():N}";
        var id = await database.CreateAccountAsync(code, "Lecturer", scenario.Faculty, membership: scenario.Department);
        await using (var change = database.Source.CreateCommand("UPDATE users SET full_name=@name WHERE id=@id"))
        {
            change.Parameters.AddWithValue("id", id);
            change.Parameters.AddWithValue("name", "=2+2 \u0001 ");
            await change.ExecuteNonQueryAsync(Cancel);
        }
        await database.CreateAccountAsync(code + "-other", "Lecturer", database.OtherFaculty, membership: database.OtherDepartment);
        var query = $"?search={code}";
        var list = await OneAsync(scenario.Dean, Lecturers + query);
        var book = await ExportWorkbook.OpenAsync(scenario.Dean, $"{Lecturers}/export{query}&page=5&pageSize=1",
            "giang-vien.xlsx", "Giảng viên", 8);
        var row = Assert.Single(book.Rows.Skip(1));
        Assert.Equal(Text(list, "staffCode"), row[0]);
        Assert.Equal(Text(list, "name")!.Replace("\u0001", ""), row[1]);
        Assert.Equal("=2+2  ", row[1]);
        Assert.Equal("Giảng viên", row[7]);
        var cell = book.Sheet.Descendants(ExportWorkbook.Spreadsheet + "c")
            .Single(value => (string?)value.Attribute("r") == "B2");
        Assert.Equal("inlineStr", (string?)cell.Attribute("t"));
        Assert.Single((await ExportWorkbook.OpenAsync(scenario.Dean, $"{Lecturers}/export{query}&facultyId={database.OtherFaculty}",
            "giang-vien.xlsx", "Giảng viên", 8)).Rows);
    }

    [Fact]
    public async Task Teaching_export_uses_scoped_plan_sections_and_missing_hours()
    {
        var scenario = await TeachingScenario.CreateAsync(database);
        var other = await TeachingScenario.CreateAsync(database);
        await scenario.SubmitOneSectionAsync();
        var path = $"{TeachingScenario.PlansPath}/{scenario.Plan}";
        var section = Assert.Single((await GetAsync(scenario.Dean, path)).GetProperty("sections").EnumerateArray());
        var workbook = await ExportWorkbook.OpenAsync(scenario.Secretary, $"{path}/export", "phan-cong-20261.xlsx", "Phân công", 11);
        var row = Assert.Single(workbook.Rows.Skip(1));
        Assert.Equal(Text(section, "classCode"), row[0]);
        Assert.Equal(Text(section.GetProperty("course"), "name"), row[2]);
        Assert.Equal(Text(section.GetProperty("lecturer"), "name"), row[8]);
        Assert.Equal("Chưa cấu hình", row[9]);
        using var answer = await scenario.Dean.GetAsync($"{TeachingScenario.PlansPath}/{other.Plan}/export", Cancel);
        Assert.Equal(HttpStatusCode.NotFound, answer.StatusCode);
    }

    [Fact]
    public async Task Thesis_export_matches_the_filtered_list_and_writes_workbook_dates()
    {
        var scenario = await CreateAsync(database);
        var other = await CreateAsync(database);
        await scenario.RegisterAsync();
        await other.RegisterAsync();
        var query = $"?semesterId={scenario.Semester}&late=true";
        var thesis = await OneAsync(scenario.Dean, ThesesPath + query);
        var workbook = await ExportWorkbook.OpenAsync(scenario.Dean, $"{ThesesPath}/export{query}", "khoa-luan.xlsx", "Khóa luận", 13);
        var row = Assert.Single(workbook.Rows.Skip(1));
        Assert.Equal(Text(thesis, "studentCode"), row[1]);
        Assert.Equal(Text(thesis, "titleVi"), row[3]);
        Assert.Equal(Text(thesis.GetProperty("supervisor"), "name"), row[6]);
        Assert.Equal("Đề cương", row[7]);
        var due = DateTime.ParseExact(Text(thesis, "dueOn")!, "yyyy-MM-dd", CultureInfo.InvariantCulture);
        Assert.Equal(due.ToOADate(), double.Parse(row[8], CultureInfo.InvariantCulture));
        Assert.Equal("Trễ hạn", row[9]);
        Assert.Single((await ExportWorkbook.OpenAsync(scenario.Dean, $"{ThesesPath}/export{query}&facultyId={other.Faculty}",
            "khoa-luan.xlsx", "Khóa luận", 13)).Rows);
    }

    [Fact]
    public async Task Research_export_has_the_rows_of_the_faculty_list_and_ignores_mine()
    {
        var scenario = await ResearchScenario.CreateAsync(database);
        var other = await ResearchScenario.CreateAsync(database);
        var title = scenario.NewTitle();
        await scenario.DeclareAsync(title, totalAuthors: 2);
        var otherId = await other.DeclareAsync(title + " khác", totalAuthors: 2);
        Assert.Equal(ResearchScenario.Done, await ResearchScenario.JoinAsync(scenario.Author, otherId));
        await other.ConfirmOnlyRequestAsync(otherId);
        await other.DeclareAsync(title + " của Khoa khác", totalAuthors: 2);
        var query = $"?search={Uri.EscapeDataString(title)}&status=PENDING";
        var list = (await GetAsync(scenario.Dean, ResearchScenario.OutputsPath + query)).GetProperty("items").EnumerateArray().ToArray();
        var own = Assert.Single(list, item => item.GetProperty("facultyId").GetGuid() == scenario.Faculty);
        var workbook = await ExportWorkbook.OpenAsync(scenario.Dean, $"{ResearchScenario.OutputsPath}/export{query}&mine=true",
            "nghien-cuu.xlsx", "Nghiên cứu", 10);
        Assert.Equal(list.Select(item => Text(item.GetProperty("content"), "title")), workbook.Rows.Skip(1).Select(cells => cells[2]));
        var row = Assert.Single(workbook.Rows, cells => cells[2] == title);
        Assert.Equal(Text(own.GetProperty("declaredBy"), "name"), row[5]);
        Assert.Equal(string.Join(", ", own.GetProperty("authors").EnumerateArray().Select(author => author.GetString())), row[6]);
        Assert.Equal("2", row[7]);
        Assert.Equal("Chờ kiểm tra", row[9]);
        Assert.Equal(3, workbook.Rows.Length);
        Assert.DoesNotContain(workbook.Rows, cells => cells[2] == title + " của Khoa khác");
    }

    [Fact]
    public async Task Syllabus_export_uses_the_filtered_course_status_and_approval()
    {
        var scenario = await SyllabusScenario.CreateAsync(database);
        await scenario.ApproveNewAsync();
        var query = $"?departmentId={scenario.Department}&status=APPROVED";
        var course = await OneAsync(scenario.Secretary, SyllabusScenario.SyllabusesPath + query);
        var workbook = await ExportWorkbook.OpenAsync(scenario.Secretary, $"{SyllabusScenario.SyllabusesPath}/export{query}",
            "de-cuong.xlsx", "Đề cương", 7);
        var row = Assert.Single(workbook.Rows.Skip(1));
        Assert.Equal(Text(course, "code"), row[0]);
        Assert.Equal(Text(course, "name"), row[1]);
        Assert.Equal("Đã duyệt", row[3]);
        Assert.Equal(course.GetProperty("approvedVersion").GetRawText(), row[4]);
        Assert.NotEmpty(row[5]);
    }

    [Fact]
    public async Task Workload_export_uses_the_same_people_and_numbers_and_represents_missing_quotas()
    {
        var scenario = await CreateAsync(database);
        var code = await database.ReadAsync<string>("SELECT staff_code FROM users WHERE id=@id", scenario.SupervisorId);
        var query = $"?academicYear=2026&search={code}&state=INCOMPLETE";
        var workload = await OneAsync(scenario.Dean, Workloads + query);
        var workbook = await ExportWorkbook.OpenAsync(scenario.Dean, $"{Workloads}/export{query}",
            "gio-ca-nam-2026.xlsx", "Giờ cả năm", 12);
        var row = Assert.Single(workbook.Rows.Skip(1));
        Assert.Equal(Text(workload.GetProperty("person"), "name"), row[1]);
        Assert.Equal("Chưa cấu hình", row[3]);
        Assert.Equal(workload.GetProperty("numbers").GetProperty("teachingHours").GetDecimal(),
            decimal.Parse(row[5], CultureInfo.InvariantCulture));
        Assert.Equal("Chưa đủ số liệu", row[11]);
        Assert.Single((await ExportWorkbook.OpenAsync(scenario.Dean, $"{Workloads}/export{query}&departmentId={database.OtherDepartment}",
            "gio-ca-nam-2026.xlsx", "Giờ cả năm", 12)).Rows);
    }

    [Fact]
    public async Task Export_accepts_20000_rows_and_refuses_one_more()
    {
        var scenario = await SyllabusScenario.CreateAsync(database);
        await using var command = database.Source.CreateCommand("""
            INSERT INTO courses (department_id,code,name,credits)
            SELECT @department,@code || '-' || number,'Học phần giới hạn',3 FROM generate_series(1,20001) number
            """);
        command.Parameters.AddWithValue("department", scenario.Department);
        command.Parameters.AddWithValue("code", Guid.NewGuid().ToString("N"));
        await command.ExecuteNonQueryAsync(Cancel);
        var export = $"{SyllabusScenario.SyllabusesPath}/export?departmentId={scenario.Department}&status=NONE&search={Uri.EscapeDataString("Học phần giới hạn")}";
        using var oversized = await scenario.Secretary.GetAsync(export, Cancel);
        Assert.Equal(HttpStatusCode.Conflict, oversized.StatusCode);
        Assert.Contains("Có hơn 20.000 dòng.", await oversized.Content.ReadAsStringAsync(Cancel), StringComparison.Ordinal);
        command.CommandText = "DELETE FROM courses WHERE code=@code || '-20001'";
        await command.ExecuteNonQueryAsync(Cancel);
        Assert.Equal(20001, (await ExportWorkbook.OpenAsync(scenario.Secretary, export, "de-cuong.xlsx", "Đề cương", 7)).Rows.Length);
    }

    private void RequireDatabase() => Assert.SkipUnless(database.IsAvailable, "Set FMS_TEST_DB to check the export permissions.");

    private static async Task<JsonElement> OneAsync(HttpClient browser, string path) =>
        Assert.Single((await GetAsync(browser, path)).GetProperty("items").EnumerateArray());

    private static string? Text(JsonElement element, string name) => element.GetProperty(name).GetString();
}
