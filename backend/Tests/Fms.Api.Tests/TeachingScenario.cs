using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Fms.Shared.Interfaces;
using Fms.Teaching.Data;
using Fms.Teaching.Models;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using NpgsqlTypes;

namespace Fms.Api.Tests;

/// <summary>A faculty of its own with two departments, so parallel tests never see each other's plans.</summary>
internal sealed class TeachingScenario
{
    internal const string PlansPath = "/api/v1/teaching-plans";
    internal const string SectionsPath = "/api/v1/course-sections";
    private static CancellationToken Cancel => TestContext.Current.CancellationToken;
    private readonly DatabaseFixture database;
    private readonly string tag = Guid.NewGuid().ToString("N")[..8];
    private int count;

    private TeachingScenario(DatabaseFixture database) => this.database = database;

    internal Guid Faculty { get; private set; }
    internal Guid Department { get; private set; }
    internal Guid OtherDepartment { get; private set; }
    internal Guid Semester { get; private set; }
    internal Guid Course { get; private set; }
    internal Guid OtherCourse { get; private set; }
    internal Guid Plan { get; private set; }
    internal Guid OtherPlan { get; private set; }
    internal Guid HeadId { get; private set; }
    internal HttpClient Head { get; private set; } = null!;
    internal HttpClient OtherHead { get; private set; } = null!;
    internal HttpClient Dean { get; private set; } = null!;
    internal HttpClient Secretary { get; private set; } = null!;

    internal static async Task<TeachingScenario> CreateAsync(DatabaseFixture database)
    {
        Assert.SkipUnless(database.IsAvailable, "Set FMS_TEST_DB to run the teaching tests.");
        var scenario = new TeachingScenario(database);
        await scenario.FillAsync();
        return scenario;
    }

    private async Task FillAsync()
    {
        Faculty = await database.CreateFacultyAsync();
        Department = await database.CreateDepartmentAsync(Faculty);
        OtherDepartment = await database.CreateDepartmentAsync(Faculty);
        Semester = await database.ReadAsync<Guid>("SELECT id FROM semesters WHERE code='20261' AND @id IS NOT NULL", Faculty);
        Course = await AddCourseAsync(Department);
        OtherCourse = await AddCourseAsync(OtherDepartment);
        HeadId = await AddPersonAsync("DepartmentHead", department: Department);
        Head = database.SignIn(HeadId);
        OtherHead = database.SignIn(await AddPersonAsync("DepartmentHead", department: OtherDepartment));
        Dean = database.SignIn(await AddPersonAsync("Dean"));
        Secretary = database.SignIn(await AddPersonAsync("Secretary"));
        // A term opens only with received sections. The office then takes this one back, so every test starts with empty plans.
        var first = Section();
        await SendAsync(first);
        Assert.Equal((HttpStatusCode.OK, null), await WriteAsync(Secretary, HttpMethod.Post, $"{PlansPath}/open", new { semesterId = Semester }));
        Plan = await FindPlanAsync(Department);
        OtherPlan = await FindPlanAsync(OtherDepartment);
        await WithdrawAsync(first.ClassCode);
        await UpdatePlansAsync();
    }

    internal Task<Guid> AddPersonAsync(string role, Guid? department = null, string? portfolio = null, Guid? membership = null) =>
        database.CreateAccountAsync($"{tag}-{role}-{++count}", role, Faculty, department, portfolio, membership);

    internal Task<Guid> AddLecturerAsync(Guid? membership = null) => AddPersonAsync("Lecturer", membership: membership ?? Department);

    internal async Task<Guid> AddCourseAsync(Guid department, Guid? major = null) => await InsertAsync("""
        INSERT INTO courses (department_id, major_id, code, name, credits) VALUES (@a, @b, @text, 'Test course', 3) RETURNING id
        """, department, major, $"{tag}{++count}");

    internal async Task<Guid> AddMajorAsync() => await InsertAsync(
        "INSERT INTO majors (faculty_id, code, name) VALUES (@a, @text, @text) RETURNING id", Faculty, null, $"M{tag}{++count}");

    internal Task ApproveMajorAsync(Guid lecturer, Guid major) =>
        InsertAsync("INSERT INTO lecturer_majors (user_id, major_id) VALUES (@a, @b) RETURNING user_id", lecturer, major);

    /// <summary>Test values only: a section of 3 credits is worth 45 hours.</summary>
    internal async Task ConfigureHoursAsync()
    {
        foreach (var (code, value) in new[] { ("HOURS_PER_CREDIT", 15), ("K_SIZE", 1), ("K_LANG_VI", 1) })
            await InsertAsync($"""
                INSERT INTO faculty_rules (faculty_id, academic_year, kind, code, value, approved_by, approved_at)
                VALUES (@a, 2026, 'COEFFICIENT', @text, {value}, @b, now()) RETURNING id
                """, Faculty, HeadId, code);
    }

    internal Task SetQuotaAsync(Guid lecturer, int hours) => InsertAsync($"""
        INSERT INTO lecturer_workloads (user_id, academic_year, teaching_quota, reduction_hours) VALUES (@a, 2026, {hours}, 0) RETURNING id
        """, lecturer);

    internal SectionContent Section(string? code = null, short weekday = 1, short first = 1, short last = 3, string room = "A101",
        Guid? course = null) => new(course ?? Course, code ?? $"{tag}-{++count}", 50, "VI", "STANDARD", [new(weekday, first, last, room)]);

    /// <summary>The training office sends a section, or sends it again with other values.</summary>
    internal async Task SendAsync(SectionContent section)
    {
        await using var command = database.Source.CreateCommand("""
            INSERT INTO received_sections (semester_id,course_id,class_code,student_count,language,class_type,sessions)
            VALUES (@semester,@course,@code,@students,@language,@type,@sessions)
            ON CONFLICT (semester_id,class_code) DO UPDATE SET course_id=EXCLUDED.course_id, student_count=EXCLUDED.student_count,
                language=EXCLUDED.language, class_type=EXCLUDED.class_type, sessions=EXCLUDED.sessions
            """);
        command.Parameters.AddWithValue("semester", Semester);
        command.Parameters.AddWithValue("course", section.CourseId);
        command.Parameters.AddWithValue("code", section.ClassCode);
        command.Parameters.AddWithValue("students", section.StudentCount);
        command.Parameters.AddWithValue("language", section.Language);
        command.Parameters.AddWithValue("type", section.ClassType);
        command.Parameters.AddWithValue("sessions", NpgsqlDbType.Jsonb, JsonSerializer.Serialize(section.Sessions, JsonSerializerOptions.Web));
        await command.ExecuteNonQueryAsync(Cancel);
    }

    /// <summary>The training office sends its data again without this section.</summary>
    internal async Task WithdrawAsync(string classCode)
    {
        await using var command = database.Source.CreateCommand("DELETE FROM received_sections WHERE class_code=@code");
        command.Parameters.AddWithValue("code", classCode);
        Assert.Equal(1, await command.ExecuteNonQueryAsync(Cancel));
    }

    /// <summary>Does what FMS does after it received new sections, for the plans of this faculty only.</summary>
    internal async Task UpdatePlansAsync()
    {
        foreach (var id in new[] { Plan, OtherPlan })
        {
            await using var connection = await database.Source.OpenConnectionAsync(Cancel);
            await using var transaction = await connection.BeginTransactionAsync(Cancel);
            var plan = await PlanLock.ByPlanAsync(connection, transaction, id, PlanScope.WholeSchool, Cancel);
            if (PlanStatus.CanBeEdited(plan!.Status))
                await database.Services.GetRequiredService<SectionUpdater>()
                    .UpdateAsync(connection, transaction, plan, Actor.System, Cancel);
            await transaction.CommitAsync(Cancel);
        }
    }

    internal async Task<Guid> AddSectionAsync(SectionContent section)
    {
        await SendAsync(section);
        await UpdatePlansAsync();
        return await database.ReadAsync<Guid>(
            $"SELECT id FROM course_sections WHERE class_code='{section.ClassCode}' AND plan_id=(SELECT p.id FROM teaching_plans p " +
            "JOIN courses c ON c.department_id=p.department_id WHERE c.id=@id)", section.CourseId);
    }

    internal async Task<(HttpStatusCode Status, string? Detail)> AssignAsync(HttpClient head, Guid section, Guid? lecturer,
        string? reason = null)
    {
        var plan = await database.ReadAsync<Guid>("SELECT plan_id FROM course_sections WHERE id=@id", section);
        return await WriteAsync(head, HttpMethod.Put, $"{SectionsPath}/{section}/assignments",
            new { lecturerId = lecturer, overloadReason = reason, version = await ReadVersionAsync(plan) });
    }

    /// <summary>Sends the current version of the plan unless the test names another one.</summary>
    internal async Task<(HttpStatusCode Status, string? Detail)> MoveAsync(HttpClient browser, string step, string? reason = null, Guid? plan = null,
        DateTimeOffset? version = null) => await WriteAsync(browser, HttpMethod.Post, $"{PlansPath}/{plan ?? Plan}/{step}",
            new { reason, version = version ?? await ReadVersionAsync(plan) });

    internal async Task<DateTimeOffset> ReadVersionAsync(Guid? plan = null) =>
        new(await database.ReadAsync<DateTime>("SELECT updated_at FROM teaching_plans WHERE id=@id", plan ?? Plan));

    internal static Task<(HttpStatusCode Status, string? Detail)> WriteAsync(HttpClient browser, HttpMethod method, string path,
        object? body = null, bool includeHeader = true) => LecturerScenario.WriteAsync(browser, method, path, body, includeHeader);

    internal static Task<JsonElement> GetAsync(HttpClient browser, string path) => browser.GetFromJsonAsync<JsonElement>(path, Cancel);

    internal Task<JsonElement> ReadPlanAsync(HttpClient browser) => GetAsync(browser, $"{PlansPath}/{Plan}");

    internal async Task<JsonElement> ReadSectionAsync(HttpClient browser, Guid section) =>
        (await ReadPlanAsync(browser)).GetProperty("sections").EnumerateArray().Single(item => item.GetProperty("id").GetGuid() == section);

    /// <summary>One section with a lecturer, submitted to the Dean.</summary>
    internal async Task<Guid> SubmitOneSectionAsync()
    {
        var section = await AddSectionAsync(Section());
        Assert.Equal((HttpStatusCode.NoContent, null), await AssignAsync(Head, section, await AddLecturerAsync()));
        Assert.Equal((HttpStatusCode.NoContent, null), await MoveAsync(Head, "submit"));
        return section;
    }

    private Task<Guid> FindPlanAsync(Guid department) =>
        database.ReadAsync<Guid>("SELECT id FROM teaching_plans WHERE department_id=@id", department);

    private async Task<Guid> InsertAsync(string sql, Guid first, Guid? second = null, string? text = null)
    {
        await using var command = database.Source.CreateCommand(sql);
        command.Parameters.AddWithValue("a", first);
        if (sql.Contains("@b")) command.Parameters.AddWithValue("b", NpgsqlDbType.Uuid, (object?)second ?? DBNull.Value);
        if (sql.Contains("@text")) command.Parameters.AddWithValue("text", text!);
        return (Guid)(await command.ExecuteScalarAsync(Cancel))!;
    }
}
