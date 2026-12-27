using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Fms.Catalog;
using Fms.Shared.Infrastructure;
using Fms.Shared.Interfaces;
using Fms.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Npgsql;

namespace Fms.Api.Tests;

/// <summary>Files of the school offices, from the folder to the database.</summary>
public sealed class SchoolDataTests(DatabaseFixture database) : IDisposable
{
    private readonly DirectoryInfo folder = Directory.CreateTempSubdirectory("fms-school-");
    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    public void Dispose() => folder.Delete(recursive: true);

    [Fact]
    public async Task Every_file_is_read()
    {
        WriteAll();
        var data = (await ReadAsync())!;
        Assert.Equal(("K1", "Khoa Một"), (data.Faculties[0].Code, data.Faculties[0].Name));
        Assert.Equal(new DateOnly(2030, 8, 19), data.Semesters[0].StartsOn);
        Assert.Equal((null, "TS"), (data.Lecturers[0].AcademicRank, data.Lecturers[0].Degree));
        Assert.Equal([new SchoolSession(1, 1, 3, "A101"), new SchoolSession(7, 4, 5, "A102")], data.Sections[0].Sessions);
        Assert.Equal(new SchoolProgram("programs.csv dòng 2", "P1", "N1", "Chương trình Một", 2029), Assert.Single(data.Programs));
        Assert.Equal([(short?)1, null], data.ProgramCourses.Select(course => course.PlannedSemester));
        Assert.Equal(["PLO1", "PLO2"], data.ProgramOutcomes.Select(outcome => outcome.Code));
        Assert.Equal(new SchoolQuota("quotas.csv dòng 2", "G1", 2030, 270, 590, 40.5m), Assert.Single(data.Quotas));
    }

    [Fact]
    public async Task Excel_files_with_a_byte_order_mark_semicolons_and_quotes_are_read()
    {
        await File.WriteAllTextAsync(Path.Combine(folder.FullName, "faculties.csv"),
            "\uFEFFname;code\r\n\"Khoa \"\"A\"\"; B\";K1\r\n;\r\n", new System.Text.UTF8Encoding(false), Cancel);
        var faculty = Assert.Single((await ReadAsync())!.Faculties);
        Assert.Equal(("K1", "Khoa \"A\"; B"), (faculty.Code, faculty.Name));
    }

    [Theory]
    [InlineData("faculties.csv", "code\nK1", "faculties.csv: dòng đầu phải có đúng các cột code, name.")]
    [InlineData("faculties.csv", "", "faculties.csv: dòng đầu phải có đúng các cột code, name.")]
    [InlineData("faculties.csv", "code,name\nK1,Khoa,thừa", "faculties.csv dòng 2: số ô không khớp với dòng đầu hoặc thiếu dấu ngoặc kép.")]
    [InlineData("faculties.csv", "code,name\nK1,Khoa Một\nK1,Khoa Hai", "faculties.csv dòng 3: code đã có ở một dòng trước.")]
    [InlineData("khoa.csv", "code,name", "khoa.csv: tên tệp không đúng.")]
    [InlineData("semesters.csv", "code,starts_on,ends_on\n20301,19/08/2030,2031-01-01", "starts_on phải là ngày dạng năm-tháng-ngày")]
    [InlineData("semesters.csv", "code,starts_on,ends_on\n20301,2031-02-01,2031-01-01", "starts_on phải trước ends_on")]
    [InlineData("courses.csv", "code,department_code,name,credits\nC1,B1,Môn,0", "courses.csv dòng 2: credits phải là số từ 1 đến 99.")]
    [InlineData("lecturers.csv", "staff_code,email,full_name,department_code,academic_rank,degree\nG1,sai,Tên Người,B1,,TS", "email không hợp lệ")]
    [InlineData("lecturers.csv", "staff_code,email,full_name,department_code,academic_rank,degree\nG1,a@example.com,Tên Người,B1,TS,", "academic_rank phải là GS hoặc PGS")]
    [InlineData("sections.csv", "semester_code,class_code,course_code,student_count,language,class_type", "phải được gửi cùng nhau")]
    [InlineData("quotas.csv", "staff_code,academic_year,teaching_quota,research_quota,reduction_hours\nG1,2030,-1,590,0", "teaching_quota phải là số giờ")]
    [InlineData("quotas.csv", "staff_code,academic_year,teaching_quota,research_quota,reduction_hours\nG1,2030,270,,0", "research_quota phải là số giờ")]
    [InlineData("quotas.csv", "staff_code,academic_year,teaching_quota,research_quota,reduction_hours\nG1,2030,270,590,271", "không được lớn hơn teaching_quota")]
    [InlineData("quotas.csv", "staff_code,academic_year,teaching_quota,research_quota,reduction_hours\nG1,2030,1,1,1\nG1,2030,1,1,1", "staff_code đã có")]
    [InlineData("majors.csv", "code,faculty_code,name\nN1,K1,", "name cần từ 2 đến 150 ký tự")]
    [InlineData("programs.csv", "code,major_code,name,first_cohort\nP1,N1,Tên,K24", "first_cohort phải là số từ 2000 đến 2100")]
    [InlineData("program_courses.csv", "program_code,course_code,knowledge_block,planned_semester\nP1,C1,Khối,0", "planned_semester phải là số")]
    [InlineData("program_courses.csv", "program_code,course_code,knowledge_block,planned_semester\nP1,C1,Khối,\nP1,C1,Khối,", "course_code đã có")]
    [InlineData("program_outcomes.csv", "program_code,code,content\nP1,PLO1,Một\nP1,PLO1,Hai", "dòng 3: code đã có")]
    [InlineData("program_outcomes.csv", "program_code,code,content\nP1,PLO1,", "content cần từ 1 đến 1000 ký tự")]
    public async Task A_wrong_file_is_refused_with_its_place(string file, string content, string expected)
    {
        Write(file, content);
        var error = await Assert.ThrowsAsync<SchoolDataException>(ReadAsync);
        Assert.Contains(expected, error.Message);
    }

    [Theory]
    [InlineData("20301,L1,T8,1,3,A1", "weekday phải là T2, T3")]
    [InlineData("20301,L1,T2,3,1,A1", "first_period không được sau last_period")]
    [InlineData("20301,L1,T2,1,3,A1\n20301,L1,T2,3,4,A1", "các buổi học của lớp L1 trùng nhau")]
    [InlineData("20301,L9,T2,1,3,A1", "không có trong sections.csv")]
    [InlineData("", "lớp L1 chưa có buổi học")]
    public async Task Wrong_sessions_are_refused(string rows, string expected)
    {
        WriteAll();
        Write("sessions.csv", $"semester_code,class_code,weekday,first_period,last_period,room\n{rows}");
        Assert.Contains(expected, (await Assert.ThrowsAsync<SchoolDataException>(ReadAsync)).Message);
    }

    [Fact]
    public async Task No_folder_setting_or_no_files_means_nothing_was_sent()
    {
        Assert.Null(await ReadAsync());
        Assert.Null(await ReadAsync(""));
        await Assert.ThrowsAsync<SchoolDataException>(() => ReadAsync(Path.Combine(folder.FullName, "missing")));
    }

    [Fact]
    public async Task Files_are_saved_once_and_new_people_get_no_role()
    {
        await using var temporary = await CreateDatabaseAsync();
        WriteAll();
        await StartAsync(temporary);
        const string state = """
            SELECT concat_ws(' ',(SELECT count(*) FROM faculties WHERE code='K1'),(SELECT string_agg(code,',') FROM departments),
                (SELECT string_agg(code,',') FROM courses),(SELECT string_agg(staff_code,',') FROM users),
                (SELECT string_agg(degree,',') FROM lecturer_profiles),(SELECT string_agg(coalesce(email,student_code),',' ORDER BY student_code) FROM students),(SELECT count(*) FROM received_sections),
                (SELECT count(*) FROM assignments))
            """;
        Assert.Equal("1 B1 C1,C2 G1 TS s1@example.com,S2 1 0", await ReadAsync<string>(temporary, state));

        const string history = "SELECT string_agg(action,',' ORDER BY action) FROM audit_logs WHERE user_id IS NULL AND record_type<>'school_data'";
        var recorded = await ReadAsync<string>(temporary, history);
        Assert.Equal("course.received,course.received,department.received,faculty.received,lecturer.titles_received,major.received,program.courses_received,program.outcomes_received,program.received,semester.received,student.received,student.received,user.received,workload.quota_received", recorded);
        await StartAsync(temporary);
        Assert.Equal(recorded, await ReadAsync<string>(temporary, history));
    }

    [Fact]
    public async Task Loading_again_keeps_roles_blocks_and_texts_and_replaces_titles()
    {
        await using var temporary = await CreateDatabaseAsync();
        WriteAll();
        await StartAsync(temporary);
        await RunAsync(temporary, """
            INSERT INTO assignments (user_id,role,faculty_id) SELECT u.id,'Lecturer',d.faculty_id FROM users u JOIN departments d ON d.id=u.department_id;
            UPDATE users SET status='BLOCKED';
            UPDATE lecturer_profiles SET research_interests='Học máy';
            INSERT INTO lecturer_qualifications (user_id,kind,title,issuer,issued_year) SELECT id,'LANGUAGE','IELTS','British Council',2020 FROM users;
            """);

        Write("lecturers.csv", "staff_code,email,full_name,department_code,academic_rank,degree\nG1,new@example.com,Tên Mới,B1,PGS,");
        await StartAsync(temporary);

        Assert.Equal("new@example.com Tên Mới BLOCKED PGS - Học máy 1 1", await ReadAsync<string>(temporary, """
            SELECT concat_ws(' ',u.email,u.full_name,u.status,p.academic_rank,coalesce(p.degree,'-'),p.research_interests,
                (SELECT count(*) FROM lecturer_qualifications),(SELECT count(*) FROM assignments))
            FROM users u JOIN lecturer_profiles p ON p.user_id=u.id
            """));
    }

    [Theory]
    [InlineData("courses.csv", "code,department_code,name,credits\nC1,B9,Môn học,3")]
    [InlineData("departments.csv", "code,faculty_code,name\nB1,K9,Bộ môn Một")]
    [InlineData("lecturers.csv", "staff_code,email,full_name,department_code,academic_rank,degree\nG1,a@example.com,Tên Người,B9,,")]
    [InlineData("students.csv", "code,faculty_code,full_name,email\nS1,K9,Sinh Viên,")]
    [InlineData("majors.csv", "code,faculty_code,name\nN1,K9,Ngành Một")]
    [InlineData("programs.csv", "code,major_code,name,first_cohort\nP1,N9,Chương trình,2029")]
    [InlineData("programs.csv", "code,major_code,name,first_cohort\nP1,N1,Chương trình,2029\nP2,N1,Chương trình,2029")]
    [InlineData("program_courses.csv", "program_code,course_code,knowledge_block,planned_semester\nP1,C9,Khối,")]
    [InlineData("program_courses.csv", "program_code,course_code,knowledge_block,planned_semester\nP9,C1,Khối,")]
    [InlineData("program_outcomes.csv", "program_code,code,content\nP9,PLO1,Một")]
    [InlineData("sections.csv", "semester_code,class_code,course_code,student_count,language,class_type\n20301,L1,C9,40,VI,CLC")]
    public async Task One_unknown_code_saves_nothing_and_FMS_still_starts(string file, string content)
    {
        await using var temporary = await CreateDatabaseAsync();
        WriteAll();
        Write(file, content);
        await StartAsync(temporary);
        Assert.Equal(0L, await ReadAsync<long>(temporary, """
            SELECT (SELECT count(*) FROM departments)+(SELECT count(*) FROM semesters)+(SELECT count(*) FROM courses)
                +(SELECT count(*) FROM users)+(SELECT count(*) FROM received_sections)+(SELECT count(*) FROM audit_logs WHERE record_type<>'school_data')
            """));
    }

    [Fact]
    public async Task An_email_of_another_person_and_a_department_of_another_faculty_are_refused()
    {
        await using var temporary = await CreateDatabaseAsync();
        WriteAll();
        await StartAsync(temporary);

        Write("lecturers.csv", "staff_code,email,full_name,department_code,academic_rank,degree\nG2,a@example.com,Người Khác,B1,,");
        await StartAsync(temporary);
        Assert.Equal("G1", await ReadAsync<string>(temporary, "SELECT string_agg(staff_code,',') FROM users"));

        WriteAll();
        Write("faculties.csv", "code,name\nK1,Khoa Một\nK2,Khoa Hai");
        Write("departments.csv", "code,faculty_code,name\nB1,K2,Bộ môn Một");
        await StartAsync(temporary);
        Assert.Equal(0L, await ReadAsync<long>(temporary, "SELECT count(*) FROM faculties WHERE code='K2'"));
    }

    [Fact]
    public async Task A_place_without_a_code_is_found_by_its_name()
    {
        await using var temporary = await CreateDatabaseAsync();
        await StartAsync(temporary);
        var count = await ReadAsync<long>(temporary, "SELECT count(*) FROM faculties");
        Write("faculties.csv", "code,name\nKHMT,khoa học máy tính");
        await StartAsync(temporary);
        Assert.Equal(count, await ReadAsync<long>(temporary, "SELECT count(*) FROM faculties"));
        Assert.Equal("khoa học máy tính", await ReadAsync<string>(temporary, "SELECT name FROM faculties WHERE code='KHMT'"));
    }

    [Fact]
    public async Task A_semester_that_was_not_sent_keeps_its_sections()
    {
        await using var temporary = await CreateDatabaseAsync();
        WriteAll();
        await StartAsync(temporary);
        Write("semesters.csv", "code,starts_on,ends_on\n20302,2031-01-20,2031-06-20");
        Write("sections.csv", "semester_code,class_code,course_code,student_count,language,class_type\n20302,L2,C1,40,EN,CLC");
        Write("sessions.csv", "semester_code,class_code,weekday,first_period,last_period,room\n20302,L2,T3,1,3,A1");
        await StartAsync(temporary);
        Assert.Equal("L1,L2", await ReadAsync<string>(temporary, "SELECT string_agg(class_code,',' ORDER BY class_code) FROM received_sections"));
    }

    [Fact]
    public async Task Sample_files_of_the_development_machine_are_valid_and_leave_the_sample_accounts_alone()
    {
        var api = Path.Combine(FindBackend(), "Fms.Api");
        foreach (var file in Directory.GetFiles(Path.Combine(api, "SampleData"), "*.csv"))
            File.Copy(file, Path.Combine(folder.FullName, Path.GetFileName(file)));
        await using var temporary = await CreateDatabaseAsync();
        await using var start = new ApiFactory(temporary.ConnectionString, "Development", enableSampleAccounts: true,
            schoolDataFolder: folder.FullName);
        using var browser = start.CreateBrowser();

        Assert.Equal("t", await ReadAsync<string>(temporary, """
            SELECT CASE WHEN (SELECT count(*) FROM received_sections)>0 AND (SELECT count(*) FROM departments WHERE name='Bộ môn mẫu')=1
                AND (SELECT count(*) FROM assignments)>=7 AND NOT EXISTS (SELECT 1 FROM users WHERE email NOT LIKE '%@example.com') THEN 't' ELSE 'f' END
            """));
    }

    [Fact]
    public async Task An_admin_loads_again_and_sees_the_mistakes_and_who_left()
    {
        const string columns = "staff_code,email,full_name,department_code,academic_rank,degree\n";
        await using var temporary = await CreateDatabaseAsync();
        WriteAll();
        Write("lecturers.csv", columns + "G1,a@example.com,Người Một,B1,,TS\nG2,b@example.com,Người Hai,B1,,\nG3,c@example.com,Người Ba,B1,,");
        await using var api = new ApiFactory(temporary.ConnectionString, schoolDataFolder: folder.FullName);
        _ = api.Services;
        await RunAsync(temporary, """
            INSERT INTO users (email,full_name) VALUES ('admin@example.com','Người Quản Trị'),('dean@example.com','Người Trưởng Khoa');
            INSERT INTO assignments (user_id,role) SELECT id,'Admin' FROM users WHERE email='admin@example.com';
            INSERT INTO assignments (user_id,role,faculty_id) SELECT u.id,'Dean',f.id FROM users u,faculties f WHERE u.email='dean@example.com' AND f.code='K1';
            INSERT INTO assignments (user_id,role,faculty_id) SELECT u.id,'Lecturer',f.id FROM users u,faculties f WHERE u.staff_code IN ('G1','G2') AND f.code='K1';
            """);
        const string person = "SELECT id FROM users WHERE email=";
        using var admin = api.CreateSignedInBrowser(await ReadAsync<Guid>(temporary, person + "'admin@example.com'"));
        using var dean = api.CreateSignedInBrowser(await ReadAsync<Guid>(temporary, person + "'dean@example.com'"));
        const string path = "/api/v1/school-data";
        Assert.Equal(HttpStatusCode.Forbidden, (await dean.GetAsync(path, Cancel)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, await DatabaseFixture.WriteAsync(dean, HttpMethod.Post, path + "/receive"));
        Assert.Equal(0, (await GetAsync(admin, path)).GetProperty("missingPeople").GetInt32());

        Write("lecturers.csv", columns + "G1,a@example.com,Người Một,B9,,TS");
        Assert.Equal(HttpStatusCode.OK, await DatabaseFixture.WriteAsync(admin, HttpMethod.Post, path + "/receive"));
        var last = (await GetAsync(admin, path)).GetProperty("items")[0];
        Assert.Equal(("Người Quản Trị", 1), (last.GetProperty("person").GetString(), last.GetProperty("problemCount").GetInt32()));
        Assert.Contains("lecturers.csv dòng 2", last.GetProperty("problems")[0].GetString());
        Assert.Equal(JsonValueKind.Null, last.GetProperty("received").ValueKind);

        // G2 and G3 left. Only G2 still has rights.
        Write("lecturers.csv", columns + "G1,a@example.com,Người Một,B1,,TS");
        Assert.Equal(HttpStatusCode.OK, await DatabaseFixture.WriteAsync(admin, HttpMethod.Post, path + "/receive"));
        var page = await GetAsync(admin, path);
        Assert.Equal((3, 1), (page.GetProperty("items").GetArrayLength(), page.GetProperty("missingPeople").GetInt32()));
        Assert.Equal(1, page.GetProperty("items")[0].GetProperty("received").GetProperty("lecturers").GetInt32());
        var missing = Assert.Single((await GetAsync(admin, "/api/v1/users?status=MISSING")).GetProperty("items").EnumerateArray());
        Assert.Equal(("G2", true), (missing.GetProperty("staffCode").GetString(), missing.GetProperty("noLongerReceived").GetBoolean()));

        // G4 is new. G2 comes back, but the role that an Admin took away does not.
        await RunAsync(temporary, "UPDATE users SET status='BLOCKED' WHERE staff_code='G3'");
        var taken = Assert.Single(missing.GetProperty("assignments").EnumerateArray()).GetProperty("id").GetGuid();
        Assert.Equal(HttpStatusCode.NoContent, await DatabaseFixture.WriteAsync(admin, HttpMethod.Delete, $"/api/v1/assignments/{taken}"));
        Write("lecturers.csv", columns + "G1,a@example.com,Người Một,B1,,TS\nG2,b@example.com,Người Hai,B1,,\nG3,c@example.com,Người Ba,B1,,\nG4,d@example.com,Người Bốn,B1,,");
        Assert.Equal(HttpStatusCode.OK, await DatabaseFixture.WriteAsync(admin, HttpMethod.Post, path + "/receive"));
        Assert.Equal(1, (await GetAsync(admin, path)).GetProperty("waitingLecturers").GetInt32());
        const string grantAll = "/api/v1/users/lecturer-roles";
        Assert.Equal(HttpStatusCode.Forbidden, await DatabaseFixture.WriteAsync(dean, HttpMethod.Post, grantAll));
        Assert.Equal(HttpStatusCode.OK, await DatabaseFixture.WriteAsync(admin, HttpMethod.Post, grantAll));
        Assert.Equal("G1 K1,G4 K1", await ReadAsync<string>(temporary, """
            SELECT string_agg(u.staff_code||' '||f.code,',' ORDER BY u.staff_code) FROM assignments a
            JOIN users u ON u.id=a.user_id JOIN faculties f ON f.id=a.faculty_id WHERE a.role='Lecturer'
            """));
        Assert.Equal(1L, await ReadAsync<long>(temporary, "SELECT count(*) FROM audit_logs WHERE action='assignment.granted'"));
        Assert.Equal(0, (await GetAsync(admin, path)).GetProperty("waitingLecturers").GetInt32());

        foreach (var file in folder.GetFiles()) file.Delete();
        Assert.Equal(HttpStatusCode.Conflict, await DatabaseFixture.WriteAsync(admin, HttpMethod.Post, path + "/receive"));
        Assert.Equal(0, (await GetAsync(admin, path)).GetProperty("missingPeople").GetInt32());

        static Task<JsonElement> GetAsync(HttpClient browser, string address) => browser.GetFromJsonAsync<JsonElement>(address, Cancel);
    }

    [Fact]
    public async Task Quotas_are_replaced_until_the_year_is_closed()
    {
        const string columns = "staff_code,academic_year,teaching_quota,research_quota,reduction_hours\n";
        const string state = "SELECT concat_ws(' ',teaching_quota,research_quota,reduction_hours) FROM lecturer_workloads";
        await using var temporary = await CreateDatabaseAsync();
        WriteAll();
        await StartAsync(temporary);
        Assert.Equal("270.00 590.00 40.50", await ReadAsync<string>(temporary, state));
        Write("quotas.csv", columns + "G1,2030,280,590,0");
        await StartAsync(temporary);
        Assert.Equal("280.00 590.00 0.00", await ReadAsync<string>(temporary, state));
        Write("quotas.csv", columns + "G1,2030,300,590,0\nG9,2030,300,590,0");
        await StartAsync(temporary);
        Assert.Equal("280.00 590.00 0.00", await ReadAsync<string>(temporary, state));

        await RunAsync(temporary, """
            UPDATE lecturer_workloads SET teaching_hours=0,thesis_hours=0,research_hours=0,overtime_hours=0,approved_by=user_id,approved_at=now(),
                faculty_id=(SELECT id FROM faculties WHERE code='K1')
            """);
        Write("quotas.csv", columns + "G1,2030,300,590,0");
        await StartAsync(temporary);
        Assert.Equal("280.00 590.00 0.00", await ReadAsync<string>(temporary, state));
    }

    [Fact]
    public async Task Changed_and_missing_outcomes_are_retired_and_an_approved_matrix_keeps_them()
    {
        const string columns = "program_code,code,content\n";
        const string outcomes = "SELECT string_agg(concat_ws(' ',code,content,CASE WHEN retired_at IS NOT NULL THEN 'cũ' END),', ' ORDER BY code,created_at,content) FROM program_outcomes";
        const string matrix = "SELECT string_agg(o.code||' '||o.content,', ' ORDER BY o.code) FROM outcome_links l JOIN program_outcomes o ON o.id=l.program_outcome_id";
        await using var temporary = await CreateDatabaseAsync();
        WriteAll();
        await StartAsync(temporary);
        await RunAsync(temporary, """
            INSERT INTO files (file_name,content_type,size_bytes,storage_key,uploaded_by) SELECT 'a.pdf','application/pdf',1,'k',id FROM users;
            INSERT INTO syllabuses (course_id,version_no,file_id,status,written_by,approved_by,approved_at)
                SELECT c.id,1,f.id,'APPROVED',u.id,u.id,now() FROM courses c,files f,users u WHERE c.code='C1';
            INSERT INTO course_outcomes (syllabus_id,position,code,content) SELECT id,1,'CLO1','x' FROM syllabuses;
            INSERT INTO outcome_links SELECT c.id,o.id FROM course_outcomes c,program_outcomes o;
            """);

        Write("program_outcomes.csv", columns + "P1,PLO1,Một đã sửa\nP1,PLO3,Ba");
        await StartAsync(temporary);
        Assert.Equal("PLO1 Một cũ, PLO1 Một đã sửa, PLO2 Hai cũ, PLO3 Ba", await ReadAsync<string>(temporary, outcomes));
        Assert.Equal("PLO1 Một, PLO2 Hai", await ReadAsync<string>(temporary, matrix));

        Write("program_outcomes.csv", columns + "P1,PLO1,Một\nP1,PLO2,Hai");
        await StartAsync(temporary);
        Assert.Equal("PLO1 Một, PLO1 Một đã sửa cũ, PLO2 Hai, PLO3 Ba cũ", await ReadAsync<string>(temporary, outcomes));
        Assert.Equal("PLO1 Một, PLO2 Hai", await ReadAsync<string>(temporary, matrix));
    }

    [Fact]
    public async Task The_courses_of_a_programme_are_replaced_and_a_programme_that_was_not_sent_stays()
    {
        const string state = "SELECT string_agg(concat_ws(' ',p.code,c.code,pc.knowledge_block,pc.planned_semester),', ' ORDER BY p.code,c.code) FROM program_courses pc JOIN programs p ON p.id=pc.program_id JOIN courses c ON c.id=pc.course_id";
        await using var temporary = await CreateDatabaseAsync();
        WriteAll();
        await StartAsync(temporary);
        Write("programs.csv", "code,major_code,name,first_cohort\nP2,N1,Chương trình Hai,2030");
        Write("program_courses.csv", "program_code,course_code,knowledge_block,planned_semester\nP2,C1,Khối mới,2");
        await StartAsync(temporary);
        Assert.Equal("P1 C1 Cơ sở ngành 1, P1 C2 Chuyên ngành, P2 C1 Khối mới 2", await ReadAsync<string>(temporary, state));
        Write("program_courses.csv", "program_code,course_code,knowledge_block,planned_semester\nP1,C2,Tự chọn,5");
        await StartAsync(temporary);
        Assert.Equal("P1 C2 Tự chọn 5, P2 C1 Khối mới 2", await ReadAsync<string>(temporary, state));
    }

    [Fact]
    public async Task Majors_and_programmes_do_not_move_and_a_mistake_changes_nothing()
    {
        await using var temporary = await CreateDatabaseAsync();
        WriteAll();
        await StartAsync(temporary);
        Write("faculties.csv", "code,name\nK1,Khoa Một\nK2,Khoa Hai");
        Write("majors.csv", "code,faculty_code,name\nN1,K2,Ngành Một");
        await StartAsync(temporary);
        Assert.Equal(0L, await ReadAsync<long>(temporary, "SELECT count(*) FROM faculties WHERE code='K2'"));

        Write("majors.csv", "code,faculty_code,name\nN1,K1,Ngành Một\nN2,K1,Ngành Hai");
        Write("programs.csv", "code,major_code,name,first_cohort\nP1,N2,Chương trình Một,2029");
        await StartAsync(temporary);
        Assert.Equal("N1", await ReadAsync<string>(temporary, "SELECT string_agg(code,',') FROM majors"));
    }

    [Fact]
    public async Task Two_programmes_of_a_major_from_the_same_cohort_are_reported_with_the_line()
    {
        await using var temporary = await CreateDatabaseAsync();
        WriteAll();
        await StartAsync(temporary);
        Write("programs.csv", "code,major_code,name,first_cohort\nP3,N1,Chương trình Ba,2031\nP2,N1,Chương trình Hai,2029");
        var data = await ReadAsync();
        await using var api = new ApiFactory(temporary.ConnectionString);
        await using var source = NpgsqlDataSource.Create(temporary.ConnectionString);
        await using var connection = await source.OpenConnectionAsync(Cancel);
        await using var transaction = await connection.BeginTransactionAsync(Cancel);
        var error = await Assert.ThrowsAsync<SchoolDataException>(() =>
            CatalogModule.ReceiveAsync(api.Services, new(data!, connection, transaction), Cancel));
        Assert.Contains("programs.csv dòng 3: ngành N1 có hai chương trình cùng áp dụng từ khóa 2029 (P1, P2).", error.Message);
    }

    private static string FindBackend()
    {
        var place = new DirectoryInfo(AppContext.BaseDirectory);
        while (!File.Exists(Path.Combine(place.FullName, "Fms.slnx"))) place = place.Parent!;
        return place.FullName;
    }

    private void WriteAll()
    {
        Write("faculties.csv", "code,name\nK1,Khoa Một");
        Write("departments.csv", "code,faculty_code,name\nB1,K1,Bộ môn Một");
        Write("semesters.csv", "code,starts_on,ends_on\n20301,2030-08-19,2031-01-19");
        Write("courses.csv", "code,department_code,name,credits\nC1,B1,Môn học,3\nC2,B1,Môn hai,2");
        Write("lecturers.csv", "staff_code,email,full_name,department_code,academic_rank,degree\nG1,A@example.com,Tên Người,B1,,TS");
        Write("students.csv", "code,faculty_code,full_name,email\nS1,K1,Sinh Viên,S1@example.com\nS2,K1,Không Email,");
        Write("sections.csv", "semester_code,class_code,course_code,student_count,language,class_type\n20301,L1,C1,40,VI,STANDARD");
        Write("sessions.csv", "semester_code,class_code,weekday,first_period,last_period,room\n20301,L1,CN,4,5,A102\n20301,L1,T2,1,3,A101");
        Write("quotas.csv", "staff_code;academic_year;teaching_quota;research_quota;reduction_hours\nG1;2030;270;590;40,5");
        Write("majors.csv", "code,faculty_code,name\nN1,K1,Ngành Một");
        Write("programs.csv", "code,major_code,name,first_cohort\nP1,N1,Chương trình Một,2029");
        Write("program_courses.csv", "program_code,course_code,knowledge_block,planned_semester\nP1,C1,Cơ sở ngành,1\nP1,C2,Chuyên ngành,");
        Write("program_outcomes.csv", "program_code,code,content\nP1,PLO1,Một\nP1,PLO2,Hai");
    }

    private void Write(string file, string content) => File.WriteAllText(Path.Combine(folder.FullName, file), content);

    private Task<SchoolData?> ReadAsync() => ReadAsync(folder.FullName);

    private static Task<SchoolData?> ReadAsync(string path)
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection([new("SchoolData:Folder", path)]).Build();
        return new SchoolDataFiles(configuration, new HostPlace()).ReadAsync(Cancel);
    }

    private Task<TemporaryDatabase> CreateDatabaseAsync()
    {
        Assert.SkipUnless(database.IsAvailable, "Set FMS_TEST_DB to run the school data tests.");
        return database.CreateDatabaseAsync();
    }

    private async Task StartAsync(TemporaryDatabase temporary)
    {
        await using var api = new ApiFactory(temporary.ConnectionString, schoolDataFolder: folder.FullName);
        Assert.NotNull(api.Services.GetRequiredService<NpgsqlDataSource>());
    }

    private static async Task RunAsync(TemporaryDatabase temporary, string sql)
    {
        await using var source = NpgsqlDataSource.Create(temporary.ConnectionString);
        await using var command = source.CreateCommand(sql);
        await command.ExecuteNonQueryAsync(Cancel);
    }

    private static async Task<T> ReadAsync<T>(TemporaryDatabase temporary, string sql)
    {
        await using var source = NpgsqlDataSource.Create(temporary.ConnectionString);
        await using var command = source.CreateCommand(sql);
        return (T)(await command.ExecuteScalarAsync(Cancel))!;
    }

    private sealed class HostPlace : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = "Production";
        public string ApplicationName { get; set; } = "Fms.Api";
        public string ContentRootPath { get; set; } = AppContext.BaseDirectory;
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }
}
