using System.Globalization;
using System.Text.RegularExpressions;
using Fms.Shared.Interfaces;

namespace Fms.Shared.Infrastructure;

public sealed partial class SchoolDataFiles
{
    private static SchoolStudentClass ReadStudentClass(CsvRow row, RowReader read) =>
        new(row.Origin, read.Text(row, "code", 1, 30), read.Text(row, "faculty_code", 1, 20),
            read.Number(row, "cohort", 2000, 2100));

    private static SchoolClassStudent ReadClassStudent(CsvRow row, RowReader read) =>
        new(row.Origin, read.Text(row, "class_code", 1, 30), read.Text(row, "student_code", 1, 20));

    private static SchoolClassAdviser ReadClassAdviser(CsvRow row, RowReader read)
    {
        var starts = read.Day(row, "starts_on");
        DateOnly? ends = row["ends_on"].Length == 0 ? null : read.Day(row, "ends_on");
        read.Require(ends is null || ends >= starts, row, "ends_on không được trước starts_on");
        return new(row.Origin, read.Text(row, "class_code", 1, 30),
            read.Text(row, "staff_code", 1, 50), starts, ends);
    }

    private static SchoolCourseResult ReadCourseResult(CsvRow row, RowReader read) =>
        new(row.Origin, read.Text(row, "semester_code", 1, 5), read.Text(row, "student_code", 1, 20),
            read.Text(row, "course_code", 1, 20), read.Text(row, "class_code", 1, 30), Score(row, read, "score"),
            read.Choice(row, "result", "PASS", "FAIL") == "PASS");

    private static SchoolStudentSemester ReadStudentSemester(CsvRow row, RowReader read) =>
        new(row.Origin, read.Text(row, "semester_code", 1, 5), read.Text(row, "student_code", 1, 20),
            Score(row, read, "average_score"), read.Number(row, "earned_credits", 0, 999),
            read.Number(row, "warning_level", 0, 9));

    private static SchoolStudentStatus ReadStudentStatus(CsvRow row, RowReader read) =>
        new(row.Origin, read.Text(row, "student_code", 1, 20), read.Choice(row, "status", "STUDYING", "EXPELLED", "GRADUATED"),
            read.Day(row, "decided_on"), read.Text(row, "semester_code", 1, 5));

    private static SchoolScholarship ReadScholarship(CsvRow row, RowReader read) =>
        new(row.Origin, read.Text(row, "semester_code", 1, 5), read.Number(row, "cohort", 2000, 2100),
            read.Text(row, "program", 1, 150), read.Number(row, "number", 1, 9999),
            read.Text(row, "student_code", 1, 20), read.Text(row, "class_code", 1, 30),
            Score(row, read, "average_score"), read.Number(row, "conduct_score", 0, 100),
            read.Text(row, "rank", 1, 50), row["note"].Length == 0 ? null : read.Text(row, "note", 0, 300));

    private static decimal Score(CsvRow row, RowReader read, string column)
    {
        var text = row[column].Replace(',', '.');
        var score = ScoreText().IsMatch(text) ? decimal.Parse(text, CultureInfo.InvariantCulture) : -1;
        read.Require(score is >= 0 and <= 10, row, $"{column} phải từ 0 đến 10, tối đa hai chữ số thập phân");
        return score;
    }

    private static void CheckAdviserPeriods(IEnumerable<SchoolClassAdviser> advisers, List<string> problems)
    {
        foreach (var group in advisers.GroupBy(row => row.ClassCode))
        {
            DateOnly? lastDay = null;
            foreach (var row in group.OrderBy(row => row.StartsOn))
            {
                if (row.StartsOn <= lastDay)
                    problems.Add($"{row.Origin}: thời gian cố vấn của lớp {row.ClassCode} bị trùng.");
                var ends = row.EndsOn ?? DateOnly.MaxValue;
                if (lastDay is null || ends > lastDay) lastDay = ends;
            }
        }
    }

    [GeneratedRegex(@"^[0-9]{1,2}(\.[0-9]{1,2})?$")]
    private static partial Regex ScoreText();
}
