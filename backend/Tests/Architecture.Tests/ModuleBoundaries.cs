using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using Fms.Accounts;
using Fms.Advising;
using Fms.Catalog;
using Fms.EOffice;
using Fms.Faculties;
using Fms.Files;
using Fms.Labs;
using Fms.Lecturers;
using Fms.Notifications;
using Fms.Research;
using Fms.Syllabuses;
using Fms.Teaching;
using Fms.Theses;
using Fms.Testing;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace Architecture.Tests;

public sealed class ModuleBoundaries
{
    private const string Shared = "Fms.Shared/Fms.Shared.csproj";
    private const string Faculties = "Modules/Faculties/Fms.Faculties.csproj";
    private const string Accounts = "Modules/Accounts/Fms.Accounts.csproj";
    private const string Lecturers = "Modules/Lecturers/Fms.Lecturers.csproj";
    private const string Catalog = "Modules/Catalog/Fms.Catalog.csproj";
    private const string Files = "Modules/Files/Fms.Files.csproj";
    private const string Notifications = "Modules/Notifications/Fms.Notifications.csproj";
    private const string Teaching = "Modules/Teaching/Fms.Teaching.csproj";
    private const string Theses = "Modules/Theses/Fms.Theses.csproj";
    private const string Research = "Modules/Research/Fms.Research.csproj";
    private const string Syllabuses = "Modules/Syllabuses/Fms.Syllabuses.csproj";
    private const string EOffice = "Modules/EOffice/Fms.EOffice.csproj";
    private const string Labs = "Modules/Labs/Fms.Labs.csproj";
    private const string Advising = "Modules/Advising/Fms.Advising.csproj";
    private const string Api = "Fms.Api/Fms.Api.csproj";

    private static readonly (Type EntryPoint, string Project, string[] Tables)[] Modules =
    [
        (typeof(FacultiesModule), Faculties, ["faculties", "departments"]),
        (typeof(AccountsModule), Accounts, ["users", "assignments", "audit_logs"]),
        (typeof(LecturersModule), Lecturers, ["lecturer_profiles", "lecturer_qualifications", "lecturer_majors",
            "faculty_rules", "lecturer_workloads"]),
        (typeof(CatalogModule), Catalog, ["semesters", "majors", "courses", "students", "programs", "program_courses",
            "program_outcomes", "student_classes"]),
        (typeof(FilesModule), Files, ["files"]),
        (typeof(NotificationsModule), Notifications, ["notifications"]),
        (typeof(TeachingModule), Teaching, ["teaching_plans", "course_sections", "section_sessions", "teaching_assignments",
            "received_sections"]),
        (typeof(ThesesModule), Theses, ["theses", "thesis_milestones", "thesis_councils", "thesis_council_members"]),
        (typeof(ResearchModule), Research, ["research_outputs", "research_authors", "student_projects", "student_project_members",
            "conferences"]),
        (typeof(SyllabusesModule), Syllabuses, ["syllabuses", "course_outcomes", "outcome_links"]),
        (typeof(EOfficeModule), EOffice, ["requests", "request_steps", "class_changes", "delegations"]),
        (typeof(LabsModule), Labs, ["lab_rooms", "lab_equipment", "lab_bookings", "equipment_reports"]),
        (typeof(AdvisingModule), Advising, ["class_advisers", "course_results", "student_semesters", "scholarship_awards", "advising_entries"]),
    ];

    private static string BackendDirectory()
    {
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
            if (File.Exists(Path.Combine(directory.FullName, "Fms.slnx"))) return directory.FullName;
        throw new DirectoryNotFoundException("Could not locate the backend solution above the test binaries.");
    }

    [Theory]
    [InlineData(Shared)]
    [InlineData(Faculties, Shared)]
    [InlineData(Accounts, Shared, Faculties)]
    [InlineData(Lecturers, Shared)]
    [InlineData(Catalog, Shared)]
    [InlineData(Files, Shared)]
    [InlineData(Notifications, Shared)]
    [InlineData(Teaching, Shared, Lecturers)]
    [InlineData(Theses, Shared, Files, Lecturers)]
    [InlineData(Research, Shared, Files, Lecturers)]
    [InlineData(Syllabuses, Shared, Files, Teaching)]
    [InlineData(EOffice, Shared, Files, Teaching)]
    [InlineData(Labs, Shared, Teaching, EOffice)]
    [InlineData(Advising, Shared, Files)]
    [InlineData(Api, Shared, Faculties, Accounts, Lecturers, Catalog, Files, Notifications, Teaching, Theses, Research, Syllabuses,
        EOffice, Labs, Advising)]
    [InlineData("Tests/Architecture.Tests/Architecture.Tests.csproj", Shared, Faculties, Accounts, Lecturers,
        Catalog, Files, Notifications, Teaching, Theses, Research, Syllabuses, EOffice, Labs, Advising, Api)]
    public void Project_references_follow_the_dependency_table(string project, params string[] expected)
    {
        var backend = BackendDirectory();
        var path = Path.Combine(backend, project);
        var references = XDocument.Load(path).Descendants("ProjectReference")
            .Select(reference => Path.GetFullPath((string)reference.Attribute("Include")!, Path.GetDirectoryName(path)!))
            .Select(reference => Path.GetRelativePath(backend, reference).Replace('\\', '/'));

        Assert.Equal(expected.Order(StringComparer.Ordinal), references.Order(StringComparer.Ordinal));
    }

    [Fact]
    public void Modules_expose_only_their_entry_points_and_interfaces()
    {
        foreach (var (entryPoint, _, _) in Modules)
        {
            var exported = entryPoint.Assembly.GetExportedTypes();
            Assert.Contains(entryPoint, exported);
            Assert.True(entryPoint.IsAbstract && entryPoint.IsSealed, $"{entryPoint.FullName} must be static.");
            Assert.All(exported, type =>
                Assert.True(type == entryPoint || type.Namespace == $"{entryPoint.Namespace}.Interfaces",
                    $"Unexpected public type {type.FullName}."));
            Assert.All(entryPoint.Assembly.GetCustomAttributes<InternalsVisibleToAttribute>(), friend =>
                Assert.EndsWith(".Tests", friend.AssemblyName));
        }
    }

    [Fact]
    public void Modules_only_write_tables_they_own()
    {
        var backend = BackendDirectory();
        foreach (var (_, project, _) in Modules)
        {
            var directory = Path.GetDirectoryName(Path.Combine(backend, project))!;
            var foreignTables = Modules.Where(module => module.Project != project).SelectMany(module => module.Tables);
            var names = string.Join('|', foreignTables.Select(Regex.Escape));
            var writes = new Regex(
                $$"""\b(?:INSERT\s+INTO|UPDATE|DELETE\s+FROM)\s+(?:ONLY\s+)?(?:"?\w+"?\s*\.\s*)?"?(?:{{names}})\b"?(?=\s|\(|;|$)""",
                RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
            foreach (var path in Directory.EnumerateFiles(directory, "*", SearchOption.AllDirectories))
            {
                var relative = Path.GetRelativePath(backend, path).Replace('\\', '/');
                if (Path.GetExtension(path) is not (".cs" or ".sql") ||
                    relative.Split('/').Any(part => part is "obj" or "bin")) continue;

                var write = writes.Match(File.ReadAllText(path));
                Assert.False(write.Success, $"{relative} writes to another module's table: {write.Value}");
            }
        }
    }

    [Fact]
    public async Task Migrated_database_has_the_expected_foreign_keys()
    {
        var server = Environment.GetEnvironmentVariable("FMS_TEST_DB");
        Assert.False(string.IsNullOrWhiteSpace(server) && Environment.GetEnvironmentVariable("CI") is not null,
            "CI must set FMS_TEST_DB so the foreign key check runs.");
        Assert.SkipUnless(!string.IsNullOrWhiteSpace(server), "Set FMS_TEST_DB to check foreign keys.");
        await using var temporary = await TemporaryDatabase.CreateAsync(server!);
        await using var api = new ApiFactory(temporary.ConnectionString);
        var database = api.Services.GetRequiredService<NpgsqlDataSource>();
        var ct = TestContext.Current.CancellationToken;

        await using var command = database.CreateCommand("""
            SELECT source_schema.nspname, source_table.relname, target_schema.nspname, target_table.relname
            FROM pg_catalog.pg_constraint fk
            JOIN pg_catalog.pg_class source_table ON source_table.oid=fk.conrelid
            JOIN pg_catalog.pg_class target_table ON target_table.oid=fk.confrelid
            JOIN pg_catalog.pg_namespace source_schema ON source_schema.oid=source_table.relnamespace
            JOIN pg_catalog.pg_namespace target_schema ON target_schema.oid=target_table.relnamespace
            WHERE fk.contype='f'
            """);
        await using var rows = await command.ExecuteReaderAsync(ct);
        var foreignKeys = new List<string>();
        while (await rows.ReadAsync(ct))
            foreignKeys.Add($"{rows.GetString(0)}.{rows.GetString(1)} → {rows.GetString(2)}.{rows.GetString(3)}");

        Assert.Equal([
            "public.advising_entries → public.files",
            "public.advising_entries → public.student_classes",
            "public.advising_entries → public.students",
            "public.advising_entries → public.users",
            "public.assignments → public.departments",
            "public.assignments → public.faculties",
            "public.assignments → public.users",
            "public.assignments → public.users",
            "public.audit_logs → public.users",
            "public.class_advisers → public.student_classes",
            "public.class_advisers → public.users",
            "public.class_changes → public.requests",
            "public.class_changes → public.semesters",
            "public.conferences → public.faculties",
            "public.conferences → public.files",
            "public.conferences → public.files",
            "public.conferences → public.users",
            "public.conferences → public.users",
            "public.conferences → public.users",
            "public.conferences → public.users",
            "public.course_outcomes → public.syllabuses",
            "public.course_results → public.courses",
            "public.course_results → public.semesters",
            "public.course_results → public.students",
            "public.course_sections → public.courses",
            "public.course_sections → public.teaching_plans",
            "public.courses → public.departments",
            "public.courses → public.majors",
            "public.delegations → public.faculties",
            "public.delegations → public.users",
            "public.delegations → public.users",
            "public.departments → public.faculties",
            "public.equipment_reports → public.lab_equipment",
            "public.equipment_reports → public.users",
            "public.equipment_reports → public.users",
            "public.faculty_rules → public.faculties",
            "public.faculty_rules → public.users",
            "public.files → public.users",
            "public.lab_bookings → public.departments",
            "public.lab_bookings → public.lab_rooms",
            "public.lab_bookings → public.users",
            "public.lab_bookings → public.users",
            "public.lab_equipment → public.lab_rooms",
            "public.lab_rooms → public.faculties",
            "public.lecturer_majors → public.majors",
            "public.lecturer_majors → public.users",
            "public.lecturer_profiles → public.users",
            "public.lecturer_qualifications → public.users",
            "public.lecturer_workloads → public.faculties",
            "public.lecturer_workloads → public.users",
            "public.lecturer_workloads → public.users",
            "public.majors → public.faculties",
            "public.notifications → public.users",
            "public.outcome_links → public.course_outcomes",
            "public.outcome_links → public.program_outcomes",
            "public.program_courses → public.courses",
            "public.program_courses → public.programs",
            "public.program_outcomes → public.programs",
            "public.programs → public.majors",
            "public.received_sections → public.courses",
            "public.received_sections → public.semesters",
            "public.request_steps → public.requests",
            "public.request_steps → public.users",
            "public.requests → public.departments",
            "public.requests → public.faculties",
            "public.requests → public.files",
            "public.requests → public.students",
            "public.requests → public.users",
            "public.research_authors → public.research_outputs",
            "public.research_authors → public.users",
            "public.research_outputs → public.files",
            "public.research_outputs → public.users",
            "public.research_outputs → public.users",
            "public.research_outputs → public.users",
            "public.scholarship_awards → public.semesters",
            "public.scholarship_awards → public.students",
            "public.section_sessions → public.course_sections",
            "public.student_classes → public.faculties",
            "public.student_project_members → public.student_projects",
            "public.student_project_members → public.students",
            "public.student_projects → public.faculties",
            "public.student_projects → public.files",
            "public.student_projects → public.files",
            "public.student_projects → public.users",
            "public.student_projects → public.users",
            "public.student_projects → public.users",
            "public.student_semesters → public.semesters",
            "public.student_semesters → public.students",
            "public.students → public.faculties",
            "public.students → public.semesters",
            "public.students → public.student_classes",
            "public.syllabuses → public.courses",
            "public.syllabuses → public.files",
            "public.syllabuses → public.users",
            "public.syllabuses → public.users",
            "public.teaching_assignments → public.course_sections",
            "public.teaching_assignments → public.users",
            "public.teaching_plans → public.departments",
            "public.teaching_plans → public.semesters",
            "public.teaching_plans → public.users",
            "public.theses → public.departments",
            "public.theses → public.semesters",
            "public.theses → public.students",
            "public.theses → public.thesis_councils",
            "public.theses → public.users",
            "public.theses → public.users",
            "public.thesis_council_members → public.thesis_councils",
            "public.thesis_council_members → public.users",
            "public.thesis_councils → public.departments",
            "public.thesis_councils → public.semesters",
            "public.thesis_councils → public.users",
            "public.thesis_milestones → public.files",
            "public.thesis_milestones → public.theses",
            "public.thesis_milestones → public.users",
            "public.users → public.departments",
        ], foreignKeys.Order(StringComparer.Ordinal));
    }
}
