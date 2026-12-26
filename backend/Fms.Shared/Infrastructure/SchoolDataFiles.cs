using System.Globalization;
using System.Net.Mail;
using System.Text.RegularExpressions;
using Fms.Shared.Http;
using Fms.Shared.Interfaces;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;

namespace Fms.Shared.Infrastructure;

/// <summary>
/// Reads the files that the offices export, from the folder in <c>SchoolData:Folder</c>, until the APIs of the school are
/// connected. The format is described in <c>backend/README.md</c>.
/// </summary>
public sealed partial class SchoolDataFiles(IConfiguration configuration, IHostEnvironment environment) : ISchoolDataSource
{
    private const string Setting = "SchoolData:Folder";
    private const int LargestCredits = 99;
    private const int MostStudents = 1000;
    // A typing check, not a rule of the school.
    private const int LastPossiblePeriod = 20;
    private const int LastPossibleSemester = 20;

    private static readonly Dictionary<string, string[]> Columns = new()
    {
        ["faculties.csv"] = ["code", "name"],
        ["departments.csv"] = ["code", "faculty_code", "name"],
        ["semesters.csv"] = ["code", "starts_on", "ends_on"],
        ["courses.csv"] = ["code", "department_code", "name", "credits"],
        ["lecturers.csv"] = ["staff_code", "email", "full_name", "department_code", "academic_rank", "degree"],
        ["students.csv"] = ["code", "faculty_code", "full_name", "email"],
        ["student_statuses.csv"] = ["student_code", "status", "decided_on", "semester_code"],
        ["scholarships.csv"] = ["semester_code", "cohort", "program", "number", "student_code", "class_code",
            "average_score", "conduct_score", "rank", "note"],
        ["sections.csv"] = ["semester_code", "class_code", "course_code", "student_count", "language", "class_type"],
        ["sessions.csv"] = ["semester_code", "class_code", "weekday", "first_period", "last_period", "room"],
        ["quotas.csv"] = ["staff_code", "academic_year", "teaching_quota", "research_quota", "reduction_hours"],
        ["majors.csv"] = ["code", "faculty_code", "name"],
        ["programs.csv"] = ["code", "major_code", "name", "first_cohort"],
        ["program_courses.csv"] = ["program_code", "course_code", "knowledge_block", "planned_semester"],
        ["program_outcomes.csv"] = ["program_code", "code", "content"],
        ["student_classes.csv"] = ["code", "faculty_code", "cohort"],
        ["class_students.csv"] = ["class_code", "student_code"],
        ["class_advisers.csv"] = ["class_code", "staff_code", "starts_on", "ends_on"],
        ["course_results.csv"] = ["semester_code", "student_code", "course_code", "class_code", "score", "result"],
        ["student_semesters.csv"] = ["semester_code", "student_code", "average_score", "earned_credits", "warning_level"],
    };

    private static readonly string[] Weekdays = ["T2", "T3", "T4", "T5", "T6", "T7", "CN"];

    public async Task<SchoolData?> ReadAsync(CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(configuration[Setting])) return null;
        var folder = Path.Combine(environment.ContentRootPath, configuration[Setting]!);
        if (!Directory.Exists(folder)) throw new SchoolDataException([$"Không tìm thấy thư mục dữ liệu {folder}."]);

        var files = Directory.GetFiles(folder, "*.csv").Select(path => Path.GetFileName(path)!).ToHashSet();
        if (files.Count == 0) return null;

        var problems = files.Where(file => !Columns.ContainsKey(file)).Order()
            .Select(file => $"{file}: tên tệp không đúng. Các tên được nhận: {string.Join(", ", Columns.Keys)}.").ToList();
        if (files.Contains("sections.csv") != files.Contains("sessions.csv"))
            problems.Add("sections.csv và sessions.csv phải được gửi cùng nhau.");
        var tables = new Dictionary<string, List<CsvRow>>();
        foreach (var (file, columns) in Columns)
            tables[file] = files.Contains(file) ? await CsvTable.ReadAsync(Path.Combine(folder, file), columns, problems, ct) : [];
        SchoolDataException.ThrowIfAny(problems);

        var reader = new RowReader(problems);
        var data = new SchoolData(
            [.. tables["faculties.csv"].Select(row => ReadFaculty(row, reader))],
            [.. tables["departments.csv"].Select(row => ReadDepartment(row, reader))],
            [.. tables["semesters.csv"].Select(row => ReadSemester(row, reader))],
            [.. tables["courses.csv"].Select(row => ReadCourse(row, reader))],
            [.. tables["lecturers.csv"].Select(row => ReadLecturer(row, reader))],
            [.. tables["students.csv"].Select(row => ReadStudent(row, reader))],
            ReadSections(tables["sections.csv"], tables["sessions.csv"], reader),
            [.. tables["quotas.csv"].Select(row => ReadQuota(row, reader))],
            [.. tables["majors.csv"].Select(row => ReadMajor(row, reader))],
            [.. tables["programs.csv"].Select(row => ReadProgram(row, reader))],
            [.. tables["program_courses.csv"].Select(row => ReadProgramCourse(row, reader))],
            [.. tables["program_outcomes.csv"].Select(row => ReadProgramOutcome(row, reader))],
            [.. tables["student_classes.csv"].Select(row => ReadStudentClass(row, reader))],
            [.. tables["class_students.csv"].Select(row => ReadClassStudent(row, reader))],
            [.. tables["class_advisers.csv"].Select(row => ReadClassAdviser(row, reader))],
            [.. tables["course_results.csv"].Select(row => ReadCourseResult(row, reader))],
            [.. tables["student_semesters.csv"].Select(row => ReadStudentSemester(row, reader))],
            [.. tables["student_statuses.csv"].Select(row => ReadStudentStatus(row, reader))],
            [.. tables["scholarships.csv"].Select(row => ReadScholarship(row, reader))]);
        CheckRepeats(data, problems);
        CheckAdviserPeriods(data.ClassAdvisers, problems);
        SchoolDataException.ThrowIfAny(problems);
        return data;
    }

    private static SchoolFaculty ReadFaculty(CsvRow row, RowReader read) =>
        new(row.Origin, read.Text(row, "code", 1, 20), read.Text(row, "name", 2, 150));

    private static SchoolDepartment ReadDepartment(CsvRow row, RowReader read) =>
        new(row.Origin, read.Text(row, "code", 1, 20), read.Text(row, "faculty_code", 1, 20), read.Text(row, "name", 2, 150));

    private static SchoolSemester ReadSemester(CsvRow row, RowReader read)
    {
        var (startsOn, endsOn) = (read.Day(row, "starts_on"), read.Day(row, "ends_on"));
        read.Require(SemesterCode().IsMatch(row["code"]), row, "code phải là năm đầu của năm học và số học kỳ, ví dụ 20261");
        read.Require(startsOn < endsOn, row, "starts_on phải trước ends_on");
        return new(row.Origin, row["code"], startsOn, endsOn);
    }

    private static SchoolCourse ReadCourse(CsvRow row, RowReader read) =>
        new(row.Origin, read.Text(row, "code", 1, 20), read.Text(row, "department_code", 1, 20), read.Text(row, "name", 2, 200),
            read.Number(row, "credits", 1, LargestCredits));

    private static SchoolLecturer ReadLecturer(CsvRow row, RowReader read) =>
        new(row.Origin, read.Text(row, "staff_code", 1, 50), read.Email(row, "email"), read.Text(row, "full_name", 2, 150),
            read.Text(row, "department_code", 1, 20), read.OptionalChoice(row, "academic_rank", "GS", "PGS"),
            read.OptionalChoice(row, "degree", "TSKH", "TS", "THS", "CN"));

    private static SchoolStudent ReadStudent(CsvRow row, RowReader read) =>
        new(row.Origin, read.Text(row, "code", 1, 20), read.Text(row, "faculty_code", 1, 20), read.Text(row, "full_name", 2, 150),
            row["email"].Length == 0 ? null : read.Email(row, "email"));

    private static SchoolQuota ReadQuota(CsvRow row, RowReader read)
    {
        var quota = new SchoolQuota(row.Origin, read.Text(row, "staff_code", 1, 50), read.Number(row, "academic_year", 2000, 2100),
            read.Hours(row, "teaching_quota"), read.Hours(row, "research_quota"), read.Hours(row, "reduction_hours"));
        read.Require(quota.ReductionHours <= quota.TeachingQuota, row, "reduction_hours không được lớn hơn teaching_quota");
        return quota;
    }

    private static SchoolMajor ReadMajor(CsvRow row, RowReader read) =>
        new(row.Origin, read.Text(row, "code", 1, 20), read.Text(row, "faculty_code", 1, 20), read.Text(row, "name", 2, 150));

    private static SchoolProgram ReadProgram(CsvRow row, RowReader read) =>
        new(row.Origin, read.Text(row, "code", 1, 30), read.Text(row, "major_code", 1, 20), read.Text(row, "name", 2, 200),
            read.Number(row, "first_cohort", 2000, 2100));

    private static SchoolProgramCourse ReadProgramCourse(CsvRow row, RowReader read) =>
        new(row.Origin, read.Text(row, "program_code", 1, 30), read.Text(row, "course_code", 1, 20), read.Text(row, "knowledge_block", 1, 200),
            row["planned_semester"].Length == 0 ? null : read.Number(row, "planned_semester", 1, LastPossibleSemester));

    private static SchoolProgramOutcome ReadProgramOutcome(CsvRow row, RowReader read) =>
        new(row.Origin, read.Text(row, "program_code", 1, 30), read.Text(row, "code", 1, 20), read.Text(row, "content", 1, 1000));

    private static List<SchoolSection> ReadSections(List<CsvRow> sections, List<CsvRow> sessions, RowReader read)
    {
        var sessionsOf = sessions.ToLookup(KeyOf);
        var known = sections.Select(KeyOf).ToHashSet();
        foreach (var row in sessions)
            read.Require(known.Contains(KeyOf(row)), row, $"lớp {row["class_code"]} của học kỳ {row["semester_code"]} không có trong sections.csv");
        return [.. sections.Select(row => new SchoolSection(row.Origin, read.Text(row, "semester_code", 1, 5),
            read.Text(row, "class_code", 1, 30), read.Text(row, "course_code", 1, 20), read.Number(row, "student_count", 0, MostStudents),
            read.Choice(row, "language", "VI", "EN"), read.Choice(row, "class_type", "STANDARD", "CLC"),
            ReadSessions(row, sessionsOf[KeyOf(row)], read)))];

        static (string, string) KeyOf(CsvRow row) => (row["semester_code"], row["class_code"]);
    }

    private static List<SchoolSession> ReadSessions(CsvRow section, IEnumerable<CsvRow> rows, RowReader read)
    {
        var sessions = rows.Select(row => ReadSession(row, read))
            .OrderBy(session => session.Weekday).ThenBy(session => session.FirstPeriod).ToList();
        read.Require(sessions.Count > 0, section, $"lớp {section["class_code"]} chưa có buổi học trong sessions.csv");
        read.Require(!sessions.Zip(sessions.Skip(1)).Any(pair => pair.First.Weekday == pair.Second.Weekday &&
            pair.Second.FirstPeriod <= pair.First.LastPeriod), section, $"các buổi học của lớp {section["class_code"]} trùng nhau");
        return sessions;
    }

    private static SchoolSession ReadSession(CsvRow row, RowReader read)
    {
        var weekday = Array.IndexOf(Weekdays, row["weekday"].ToUpperInvariant()) + 1;
        read.Require(weekday > 0, row, $"weekday phải là {string.Join(", ", Weekdays)}");
        var (first, last) = (read.Number(row, "first_period", 1, LastPossiblePeriod), read.Number(row, "last_period", 1, LastPossiblePeriod));
        read.Require(first <= last, row, "first_period không được sau last_period");
        return new((short)weekday, first, last, read.Text(row, "room", 1, 50));
    }

    private static void CheckRepeats(SchoolData data, List<string> problems)
    {
        Check("code", data.Faculties, row => row.Code, row => row.Origin);
        Check("code", data.Departments, row => row.Code, row => row.Origin);
        Check("code", data.Semesters, row => row.Code, row => row.Origin);
        Check("code", data.Courses, row => row.Code, row => row.Origin);
        Check("staff_code", data.Lecturers, row => row.StaffCode, row => row.Origin);
        Check("email", data.Lecturers, row => row.Email, row => row.Origin);
        Check("code", data.Students, row => row.Code, row => row.Origin);
        Check("email", data.Students, row => row.Email ?? "", row => row.Origin);
        Check("class_code", data.Sections, row => $"{row.SemesterCode}/{row.ClassCode}", row => row.Origin);
        Check("staff_code", data.Quotas, row => $"{row.AcademicYear}/{row.StaffCode}", row => row.Origin);
        Check("code", data.Majors, row => row.Code, row => row.Origin);
        Check("code", data.Programs, row => row.Code, row => row.Origin);
        Check("course_code", data.ProgramCourses, row => $"{row.ProgramCode}/{row.CourseCode}", row => row.Origin);
        Check("code", data.ProgramOutcomes, row => $"{row.ProgramCode}/{row.Code}", row => row.Origin);
        Check("code", data.StudentClasses, row => row.Code, row => row.Origin);
        Check("student_code", data.ClassStudents, row => row.StudentCode, row => row.Origin);
        Check("course_code", data.CourseResults, row => $"{row.SemesterCode}/{row.StudentCode}/{row.CourseCode}", row => row.Origin);
        Check("student_code", data.StudentSemesters, row => $"{row.SemesterCode}/{row.StudentCode}", row => row.Origin);
        Check("student_code", data.StudentStatuses, row => row.StudentCode, row => row.Origin);
        Check("student_code", data.Scholarships, row => $"{row.SemesterCode}/{row.StudentCode}", row => row.Origin);

        void Check<T>(string column, IEnumerable<T> rows, Func<T, string> key, Func<T, string> origin) =>
            problems.AddRange(rows.GroupBy(key).Where(group => group.Key.Length > 0).SelectMany(group => group.Skip(1))
                .Select(row => $"{origin(row)}: {column} đã có ở một dòng trước."));
    }

    [GeneratedRegex("^20[0-9]{2}[1-9]$")]
    private static partial Regex SemesterCode();

    [GeneratedRegex(@"^[0-9]{1,4}(\.[0-9]{1,2})?$")]
    private static partial Regex HoursText();

    /// <summary>Reads values and collects the problems, so that one run reports all of them.</summary>
    private sealed class RowReader(List<string> problems)
    {
        internal void Require(bool isRight, CsvRow row, string problem)
        {
            if (!isRight) problems.Add($"{row.Origin}: {problem}.");
        }

        internal string Text(CsvRow row, string column, int shortest, int longest)
        {
            Require(InputText.HasLength(row[column], shortest, longest), row, $"{column} cần từ {shortest} đến {longest} ký tự");
            return row[column];
        }

        internal string Email(CsvRow row, string column)
        {
            var email = row[column].ToLowerInvariant();
            Require(MailAddress.TryCreate(email, out var address) && address.Address == email, row, $"{column} không hợp lệ");
            return email;
        }

        internal short Number(CsvRow row, string column, short smallest, int largest)
        {
            var isNumber = short.TryParse(row[column], NumberStyles.None, CultureInfo.InvariantCulture, out var number);
            Require(isNumber && number >= smallest && number <= largest, row, $"{column} phải là số từ {smallest} đến {largest}");
            return number;
        }

        /// <summary>A Vietnamese Excel writes 270,5 and others 270.5.</summary>
        internal decimal Hours(CsvRow row, string column)
        {
            var text = row[column].Replace(',', '.');
            var isRight = HoursText().IsMatch(text);
            Require(isRight, row, $"{column} phải là số giờ từ 0 đến 9999,99");
            return isRight ? decimal.Parse(text, CultureInfo.InvariantCulture) : 0;
        }

        internal DateOnly Day(CsvRow row, string column)
        {
            Require(DateOnly.TryParseExact(row[column], "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var day),
                row, $"{column} phải là ngày dạng năm-tháng-ngày, ví dụ 2026-08-17");
            return day;
        }

        internal string Choice(CsvRow row, string column, params string[] choices)
        {
            Require(choices.Contains(row[column]), row, $"{column} phải là {string.Join(" hoặc ", choices)}");
            return row[column];
        }

        internal string? OptionalChoice(CsvRow row, string column, params string[] choices) =>
            row[column].Length == 0 ? null : Choice(row, column, choices);
    }
}
