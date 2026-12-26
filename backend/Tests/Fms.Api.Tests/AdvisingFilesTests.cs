using System.Collections.Concurrent;
using Fms.Testing;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Npgsql;
using static Fms.Api.Tests.AdvisingScenario;

namespace Fms.Api.Tests;

public sealed class AdvisingFilesTests(DatabaseFixture database) : IDisposable
{
    private readonly DirectoryInfo folder = Directory.CreateTempSubdirectory("fms-advising-");
    private const string Statuses = "student_code;status;decided_on;semester_code";
    private const string Awards = "semester_code;cohort;program;number;student_code;class_code;average_score;conduct_score;rank;note";
    private const string Results = "semester_code,student_code,course_code,class_code,score,result";
    private const string Summaries = "semester_code,student_code,average_score,earned_credits,warning_level";
    private const string Periods = "class_code,staff_code,starts_on,ends_on";

    [Fact]
    public async Task Sample_data_imports_twice_without_any_further_changes()
    {
        await using var db = await CreateDatabaseAsync();
        var backend = new DirectoryInfo(AppContext.BaseDirectory);
        while (!File.Exists(Path.Combine(backend.FullName, "Fms.slnx"))) backend = backend.Parent!;
        var samples = Path.Combine(backend.FullName, "Fms.Api", "SampleData");
        await StartAsync(db, samples);
        await using var source = NpgsqlDataSource.Create(db.ConnectionString);
        Assert.True(await ReadAsync<long>(source, "SELECT count(*) FROM course_results") > 0);
        Assert.True(await ReadAsync<long>(source, "SELECT count(*) FROM student_semesters") > 0);
        Assert.True(await ReadAsync<long>(source, "SELECT count(*) FROM scholarship_awards") > 0);
        Assert.Equal(2, await ReadAsync<long>(source, "SELECT count(*) FROM students WHERE study_status<>'STUDYING'"));
        const string state = """
            SELECT concat_ws('|', (SELECT jsonb_agg(c ORDER BY c.code) FROM student_classes c),
                (SELECT jsonb_agg(s ORDER BY s.student_code) FROM students s),
                (SELECT jsonb_agg(a ORDER BY a.id) FROM class_advisers a),
                (SELECT jsonb_agg(w ORDER BY w.id) FROM scholarship_awards w),
                (SELECT jsonb_agg(r ORDER BY r.id) FROM course_results r),
                (SELECT jsonb_agg(ss ORDER BY ss.student_id, ss.semester_id) FROM student_semesters ss),
                (SELECT count(*) FROM audit_logs WHERE record_type<>'school_data'), (SELECT count(*) FROM notifications))
            """;
        var before = await ReadAsync<string>(source, state);
        await StartAsync(db, samples);
        Assert.Equal(before, await ReadAsync<string>(source, state));
    }

    [Theory]
    [InlineData("student_classes.csv", "code,faculty_code,cohort\nA,K1,1999")]
    [InlineData("student_classes.csv", "code,faculty_code,cohort\nA,K1,2101")]
    [InlineData("student_classes.csv", "code,faculty_code,cohort\n,K1,2026")]
    [InlineData("student_classes.csv", "code,faculty_code,cohort\n1234567890123456789012345678901,K1,2026")]
    [InlineData("student_classes.csv", "code,faculty_code,cohort\nA,K1,2026\nA,K1,2027", 3)]
    [InlineData("class_advisers.csv", Periods + "\nA,G1,01/02/2026,")]
    [InlineData("class_advisers.csv", Periods + "\nA,G1,2020-01-01,\nA,G2,2021-01-01,", 3)]
    [InlineData("course_results.csv", Results + "\n20854,S1,C1,,0,FAIL")]
    [InlineData("course_results.csv", Results + "\n20854,S1,C1,1234567890123456789012345678901,8,PASS")]
    [InlineData("course_results.csv", Results + "\n20854,S1,C1,A-1,-1,FAIL")]
    [InlineData("student_semesters.csv", Summaries + "\n20854,S1,10.01,10,0")]
    [InlineData("student_semesters.csv", Summaries + "\n20854,S1,8.001,10,0")]
    [InlineData("student_semesters.csv", Summaries + "\n20854,S1,8,-1,0")]
    [InlineData("student_semesters.csv", Summaries + "\n20854,S1,8,10,-1")]
    [InlineData("student_classes.csv", "code,faculty_code,cohort\nA,UNKNOWN,2026")]
    [InlineData("class_students.csv", "class_code,student_code\nUNKNOWN,S1")]
    [InlineData("class_students.csv", "class_code,student_code\nA,UNKNOWN")]
    [InlineData("class_students.csv", "class_code,student_code\nA,S2")]
    [InlineData("class_students.csv", "class_code,student_code\nA,S1\nA,S1", 3)]
    [InlineData("class_advisers.csv", Periods + "\nA,UNKNOWN,2020-01-01,")]
    [InlineData("class_advisers.csv", Periods + "\nUNKNOWN,G1,2020-01-01,")]
    [InlineData("class_advisers.csv", Periods + "\nA,G1,2020-01-01,2019-12-31")]
    [InlineData("class_advisers.csv", Periods + "\nA,G1,2020-01-01,2020-12-31\nA,G2,2020-12-31,", 3)]
    [InlineData("course_results.csv", Results + "\n20854,S1,UNKNOWN,A-1,8,PASS")]
    [InlineData("course_results.csv", Results + "\n20855,S1,C1,A-1,8,PASS")]
    [InlineData("course_results.csv", Results + "\n20854,UNKNOWN,C1,A-1,8,PASS")]
    [InlineData("course_results.csv", Results + "\n20854,S1,C1,A-1,10.01,PASS")]
    [InlineData("course_results.csv", Results + "\n20854,S1,C1,A-1,7.555,PASS")]
    [InlineData("course_results.csv", Results + "\n20854,S1,C1,A-1,7,YES")]
    [InlineData("course_results.csv", Results + "\n20854,S1,C1,A-1,7,PASS\n20854,S1,C1,A-2,8,PASS", 3)]
    [InlineData("student_semesters.csv", Summaries + "\n20855,S1,7,99,0")]
    [InlineData("student_semesters.csv", Summaries + "\n20854,UNKNOWN,7,99,0")]
    [InlineData("student_semesters.csv", Summaries + "\n20854,S1,7,1000,0")]
    [InlineData("student_semesters.csv", Summaries + "\n20854,S1,7,99,10")]
    [InlineData("student_semesters.csv", Summaries + "\n20854,S1,7,99,0\n20854,S1,7,99,0", 3)]
    [InlineData("student_statuses.csv", Statuses + "\n;EXPELLED;2026-01-01;20854")]
    [InlineData("student_statuses.csv", Statuses + "\nS1;;2026-01-01;20854")]
    [InlineData("student_statuses.csv", Statuses + "\nS1;LEFT;2026-01-01;20854")]
    [InlineData("student_statuses.csv", Statuses + "\nS1;GRADUATED;;20854")]
    [InlineData("student_statuses.csv", Statuses + "\nS1;STUDYING;2026-02-30;20854")]
    [InlineData("student_statuses.csv", Statuses + "\nS1;STUDYING;2026-01-01;")]
    [InlineData("student_statuses.csv", Statuses + "\nS1;EXPELLED;2026-01-01;20759")]
    [InlineData("student_statuses.csv", Statuses + "\nS9;STUDYING;2026-01-01;20854")]
    [InlineData("student_statuses.csv", Statuses + "\nS1;EXPELLED;2026-01-01;20854\nS1;STUDYING;2026-01-02;20854", 3)]
    [InlineData("scholarships.csv", Awards + "\n;2023;KS;1;S1;A;7;90;Khá;")]
    [InlineData("scholarships.csv", Awards + "\n20759;2023;KS;1;S1;A;7;90;Khá;")]
    [InlineData("scholarships.csv", Awards + "\n20854;1999;KS;1;S1;A;7;90;Khá;")]
    [InlineData("scholarships.csv", Awards + "\n20854;2101;KS;1;S1;A;7;90;Khá;")]
    [InlineData("scholarships.csv", Awards + "\n20854;2023;;1;S1;A;7;90;Khá;")]
    [InlineData("scholarships.csv", Awards + "\n20854;2023;aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa;1;S1;A;7;90;Khá;")]
    [InlineData("scholarships.csv", Awards + "\n20854;2023;KS;0;S1;A;7;90;Khá;")]
    [InlineData("scholarships.csv", Awards + "\n20854;2023;KS;10000;S1;A;7;90;Khá;")]
    [InlineData("scholarships.csv", Awards + "\n20854;2023;KS;1;;A;7;90;Khá;")]
    [InlineData("scholarships.csv", Awards + "\n20854;2023;KS;1;S9;A;7;90;Khá;")]
    [InlineData("scholarships.csv", Awards + "\n20854;2023;KS;1;S1;;7;90;Khá;")]
    [InlineData("scholarships.csv", Awards + "\n20854;2023;KS;1;S1;aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa;7;90;Khá;")]
    [InlineData("scholarships.csv", Awards + "\n20854;2023;KS;1;S1;A;-1;90;Khá;")]
    [InlineData("scholarships.csv", Awards + "\n20854;2023;KS;1;S1;A;10.01;90;Khá;")]
    [InlineData("scholarships.csv", Awards + "\n20854;2023;KS;1;S1;A;7.001;90;Khá;")]
    [InlineData("scholarships.csv", Awards + "\n20854;2023;KS;1;S1;A;7;-1;Khá;")]
    [InlineData("scholarships.csv", Awards + "\n20854;2023;KS;1;S1;A;7;101;Khá;")]
    [InlineData("scholarships.csv", Awards + "\n20854;2023;KS;1;S1;A;7;90;;")]
    [InlineData("scholarships.csv", Awards + "\n20854;2023;KS;1;S1;A;7;90;aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa;")]
    [InlineData("scholarships.csv", Awards + "\n20854;2023;KS;1;S1;A;7;90;Khá;aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa")]
    [InlineData("scholarships.csv", Awards + "\n20854;2023;KS;1;S1;A;7;90;Khá;\n20854;2023;KS;1;S1;A;7;90;Khá;", 3)]
    public async Task An_invalid_row_reports_its_location_and_rolls_back_the_delivery(string file, string content, int line = 2)
    {
        await using var db = await CreateDatabaseAsync();
        WriteAll();
        Write(file, content);
        using var output = new ErrorLog();
        await StartAsync(db, folder.FullName, output);
        var message = string.Join('\n', output.Messages);
        Assert.Contains($"{file} dòng {line}", message);
        if (file == "class_students.csv" && content.EndsWith("A,S2", StringComparison.Ordinal))
            Assert.Contains("sinh viên S2 không thuộc Khoa của lớp A.", message);
        await using var source = NpgsqlDataSource.Create(db.ConnectionString);
        Assert.Equal(0, await ReadAsync<long>(source, "SELECT count(*) FROM courses WHERE code='C1'"));
        Assert.Equal(0, await ReadAsync<long>(source, "SELECT count(*) FROM student_classes"));
        Assert.Equal(0, await ReadAsync<long>(source, "SELECT count(*) FROM students"));
        Assert.Equal(0, await ReadAsync<long>(source, "SELECT count(*) FROM scholarship_awards"));
        Assert.Equal(0, await ReadAsync<long>(source, "SELECT count(*) FROM audit_logs WHERE action LIKE '%.received'"));
        Assert.Equal(0, await ReadAsync<long>(source, "SELECT count(*) FROM notifications"));
    }

    [Fact]
    public async Task Replacing_a_period_and_office_grades_records_only_nonsensitive_history()
    {
        await using var db = await CreateDatabaseAsync();
        WriteAll();
        await StartAsync(db, folder.FullName);
        await using var source = NpgsqlDataSource.Create(db.ConnectionString);
        Assert.Equal(7.5m, await ReadAsync<decimal>(source, "SELECT score FROM course_results"));
        Write("class_advisers.csv", Periods + "\nA,G2,2020-01-01,");
        Write("course_results.csv", Results + "\n20854,S1,C1,A-1,9.25,PASS");
        await StartAsync(db, folder.FullName);
        Assert.Equal("G2", await ReadAsync<string>(source, "SELECT u.staff_code FROM class_advisers a JOIN users u ON u.id=a.lecturer_id"));
        Assert.Equal(9.25m, await ReadAsync<decimal>(source, "SELECT score FROM course_results"));
        Assert.Equal(1, await ReadAsync<long>(source, "SELECT count(*) FROM audit_logs WHERE action='class_adviser.removed'"));
        Assert.Equal(1, await ReadAsync<long>(source, "SELECT count(*) FROM notifications WHERE kind='class_warnings.received'"));
        Assert.Equal(2, await ReadAsync<long>(source, """
            SELECT count(*) FROM audit_logs WHERE action='course_results.received'
                AND new_value ?& ARRAY['added','changed'] AND NOT new_value ? 'score'
            """));
        Write("student_classes.csv", "code,faculty_code,cohort\nA,K2,2026");
        using var errors = new ErrorLog();
        await StartAsync(db, folder.FullName, errors);
        Assert.Contains("student_classes.csv dòng 2", string.Join('\n', errors.Messages));
        Assert.Equal("K1", await ReadAsync<string>(source,
            "SELECT f.code FROM student_classes c JOIN faculties f ON f.id=c.faculty_id WHERE c.code='A'"));
    }

    [Fact]
    public async Task Only_changed_positive_levels_in_the_newest_term_notify_the_current_adviser_once_per_class()
    {
        await using var db = await CreateDatabaseAsync();
        WriteAll();
        Write("semesters.csv", "code,starts_on,ends_on\n20854,2020-01-01,2020-12-31\n20855,2021-01-01,2021-12-31");
        Write("students.csv", "code,faculty_code,full_name,email\nS1,K1,Sinh Viên Một,\nS2,K1,Sinh Viên Hai,");
        Write("class_students.csv", "class_code,student_code\nA,S1\nA,S2");
        Write("class_advisers.csv", Periods + "\nA,G1,2010-01-01,2019-12-31\nA,G2,2020-01-01,");
        Write("student_semesters.csv", Summaries + "\n20854,S1,4,0,1\n20855,S1,5,0,2\n20855,S2,7,999,3");
        await StartAsync(db, folder.FullName);
        await using var source = NpgsqlDataSource.Create(db.ConnectionString);
        const string messages = """
            SELECT string_agg(u.staff_code || '/' || n.kind || '/' || c.code, ',' ORDER BY n.kind)
            FROM notifications n JOIN users u ON u.id=n.user_id JOIN student_classes c ON c.id=n.record_id
            WHERE n.record_type='student_classes'
            """;
        const string first = "G2/class_adviser.received/A,G2/class_warnings.received/A";
        Assert.Equal(first, await ReadAsync<string>(source, messages));
        Write("student_semesters.csv", Summaries + "\n20854,S1,4,0,3\n20855,S1,\"7,5\",10,2\n20855,S2,7,999,0");
        await StartAsync(db, folder.FullName);
        Assert.Equal(first, await ReadAsync<string>(source, messages));
        Write("student_semesters.csv", Summaries + "\n20855,S1,7.5,10,4");
        await StartAsync(db, folder.FullName);
        Assert.Equal(first + ",G2/class_warnings.received/A", await ReadAsync<string>(source, messages));
        Assert.Equal(5, await ReadAsync<long>(source, """
            SELECT count(*) FROM audit_logs WHERE action='student_semesters.received' AND user_id IS NULL
                AND record_type='semesters' AND old_value IS NULL AND new_value - 'added' - 'changed' = '{}'::jsonb
            """));
        Assert.Equal(1, await ReadAsync<long>(source, """
            SELECT count(*) FROM audit_logs WHERE action='student_semesters.received'
                AND new_value='{"added":0,"changed":2}'::jsonb
            """));
    }

    [Fact]
    public async Task Rows_that_are_not_sent_again_stay_and_a_student_in_a_class_keeps_the_faculty()
    {
        await using var db = await CreateDatabaseAsync();
        WriteAll();
        Write("student_classes.csv", "code,faculty_code,cohort\nA,K1,2026\nB,K1,2026");
        Write("class_advisers.csv", Periods + "\nA,G1,2020-01-01,\nB,G2,2020-01-01,");
        await StartAsync(db, folder.FullName);
        Write("class_advisers.csv", Periods + "\nA,G1,2020-01-01,2020-06-30\nA,G2,2999-01-01,");
        Write("course_results.csv", Results);
        Write("student_semesters.csv", Summaries);
        await StartAsync(db, folder.FullName);
        await using var source = NpgsqlDataSource.Create(db.ConnectionString);
        Assert.Equal("A/G1,A/G2,B/G2", await ReadAsync<string>(source, """
            SELECT string_agg(c.code || '/' || u.staff_code, ',' ORDER BY c.code, a.starts_on) FROM class_advisers a
            JOIN student_classes c ON c.id=a.class_id JOIN users u ON u.id=a.lecturer_id
            """));
        Assert.Equal(1, await ReadAsync<long>(source, "SELECT count(*) FROM course_results"));
        Assert.Equal(1, await ReadAsync<long>(source, "SELECT count(*) FROM student_semesters"));
        Assert.Equal(2, await ReadAsync<long>(source, """
            SELECT count(*) FROM notifications n JOIN users u ON u.id=n.user_id
            WHERE n.kind='class_adviser.received' AND u.staff_code='G2'
            """));
        Write("students.csv", "code,faculty_code,full_name,email\nS1,K2,Sinh Viên Một,\nS2,K2,Sinh Viên Hai,");
        using var errors = new ErrorLog();
        await StartAsync(db, folder.FullName, errors);
        Assert.Contains("students.csv dòng 2: sinh viên S1 không thuộc Khoa của lớp A.", string.Join('\n', errors.Messages));
    }

    [Fact]
    public async Task A_newer_semester_of_another_faculty_does_not_silence_a_warning()
    {
        await using var db = await CreateDatabaseAsync();
        WriteAll();
        Write("semesters.csv", "code,starts_on,ends_on\n20854,2020-01-01,2020-12-31\n20855,2021-01-01,2021-12-31");
        Write("student_semesters.csv", Summaries + "\n20854,S1,4,0,1\n20855,S2,8,10,0");
        await StartAsync(db, folder.FullName);
        await using var source = NpgsqlDataSource.Create(db.ConnectionString);
        Assert.Equal(1, await ReadAsync<long>(source, "SELECT count(*) FROM notifications WHERE kind='class_warnings.received'"));
    }

    [Fact]
    public async Task Status_changes_control_warnings_and_only_delivered_semesters_replace_their_awards()
    {
        await using var db = await CreateDatabaseAsync();
        WriteAll();
        Write("semesters.csv", "code,starts_on,ends_on\n20854,2020-01-01,2020-12-31\n20754,2021-01-01,2021-12-31");
        Write("student_statuses.csv", Statuses + "\nS1;EXPELLED;2020-06-01;20854\nS2;GRADUATED;2020-06-02;20854");
        Write("scholarships.csv", Awards + "\n20854;2023;KS;1;S2;B;8;99;Giỏi;\n20754;2023;KS;1;S1;A;7.5;90;Khá;" +
            "\n20854;2023;KS;2;S1;A;7,25;90;Khá;");
        await StartAsync(db, folder.FullName);
        await using var source = NpgsqlDataSource.Create(db.ConnectionString);
        const string warnings = "SELECT count(*) FROM notifications WHERE kind='class_warnings.received'";
        Assert.Equal(0, await ReadAsync<long>(source, warnings));
        Assert.Equal(7.25m, await ReadAsync<decimal>(source, "SELECT average_score FROM scholarship_awards WHERE position=2"));
        Assert.Equal(2, await ReadAsync<long>(source, """
            SELECT count(*) FROM audit_logs WHERE action='student.status_received' AND record_type='students' AND user_id IS NULL
                AND old_value='{"studyStatus":"STUDYING","statusDecidedOn":null,"statusSemesterId":null}'::jsonb
                AND new_value ?& ARRAY['studyStatus','statusDecidedOn','statusSemesterId']
            """));
        await StartAsync(db, folder.FullName);
        Assert.Equal(2, await ReadAsync<long>(source, "SELECT count(*) FROM audit_logs WHERE action='student.status_received'"));
        Assert.Equal(2, await ReadAsync<long>(source, "SELECT count(*) FROM audit_logs WHERE action='scholarships.received'"));
        Write("student_statuses.csv", Statuses + "\nS1;STUDYING;2021-06-01;20754");
        Write("student_semesters.csv", Summaries + "\n20854,S1,7.5,10,3");
        Write("scholarships.csv", Awards + "\n20854;2023;KS;1;S1;A;8.25;90;Giỏi;Đã sửa");
        await StartAsync(db, folder.FullName);
        Assert.Equal(1, await ReadAsync<long>(source, warnings));
        Assert.Equal("STUDYING", await ReadAsync<string>(source, "SELECT study_status FROM students WHERE student_code='S1'"));
        Assert.Equal("GRADUATED", await ReadAsync<string>(source, "SELECT study_status FROM students WHERE student_code='S2'"));
        Assert.Equal(2, await ReadAsync<long>(source, "SELECT count(*) FROM scholarship_awards WHERE position=1"));
        Assert.Equal(7.5m, await ReadAsync<decimal>(source, """
            SELECT average_score FROM scholarship_awards w JOIN semesters t ON t.id=w.semester_id WHERE t.code='20754'
            """));
        Assert.Equal(1, await ReadAsync<long>(source, """
            SELECT count(*) FROM audit_logs WHERE action='scholarships.received' AND record_type='semesters'
                AND user_id IS NULL AND old_value IS NULL AND new_value='{"added":0,"changed":1,"removed":1}'::jsonb
            """));
        Assert.Equal(0, await ReadAsync<long>(source, """
            SELECT count(*) FROM audit_logs WHERE action LIKE '%warning%' OR new_value::text ILIKE '%warning%'
                OR old_value::text ILIKE '%warning%'
            """));
    }

    private Task<TemporaryDatabase> CreateDatabaseAsync()
    {
        Assert.SkipUnless(database.IsAvailable, "Set FMS_TEST_DB to run the advising file tests.");
        return database.CreateDatabaseAsync();
    }

    private static async Task StartAsync(TemporaryDatabase db, string folder, ErrorLog? output = null)
    {
        await using var api = new ApiFactory(db.ConnectionString, schoolDataFolder: folder);
        if (output is null)
        {
            Assert.NotNull(api.Services.GetRequiredService<NpgsqlDataSource>());
            return;
        }
        await using var logged = api.WithWebHostBuilder(builder =>
            builder.ConfigureLogging(logging => logging.AddProvider(output)));
        Assert.NotNull(logged.Services.GetRequiredService<NpgsqlDataSource>());
    }

    private static async Task<T> ReadAsync<T>(NpgsqlDataSource source, string sql)
    {
        await using var command = source.CreateCommand(sql);
        return (T)(await command.ExecuteScalarAsync(Cancel))!;
    }

    private void WriteAll()
    {
        Write("faculties.csv", "code,name\nK1,Khoa Một\nK2,Khoa Hai");
        Write("departments.csv", "code,faculty_code,name\nB1,K1,Bộ môn Một");
        Write("semesters.csv", "code,starts_on,ends_on\n20854,2020-01-01,2020-12-31");
        Write("courses.csv", "code,department_code,name,credits\nC1,B1,Môn học,3");
        Write("lecturers.csv", "staff_code,email,full_name,department_code,academic_rank,degree\nG1,g1@example.com,Người Một,B1,,TS\nG2,g2@example.com,Người Hai,B1,,TS");
        Write("students.csv", "code,faculty_code,full_name,email\nS1,K1,Sinh Viên Một,\nS2,K2,Sinh Viên Hai,");
        Write("student_classes.csv", "code,faculty_code,cohort\nA,K1,2026");
        Write("class_students.csv", "class_code,student_code\nA,S1");
        Write("class_advisers.csv", Periods + "\nA,G1,2020-01-01,");
        Write("course_results.csv", Results + "\n20854,S1,C1,A-1,\"7,5\",PASS");
        Write("student_semesters.csv", Summaries + "\n20854,S1,7.5,10,2");
    }

    private void Write(string file, string content) => File.WriteAllText(Path.Combine(folder.FullName, file), content);

    public void Dispose() => folder.Delete(recursive: true);

    private sealed class ErrorLog : ILoggerProvider, ILogger
    {
        internal ConcurrentQueue<string> Messages { get; } = new();
        public ILogger CreateLogger(string categoryName) => this;
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel logLevel) => logLevel >= LogLevel.Error;
        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception,
            Func<TState, Exception?, string> formatter)
        {
            if (IsEnabled(logLevel)) Messages.Enqueue(formatter(state, exception));
        }
        public void Dispose() { }
    }
}
