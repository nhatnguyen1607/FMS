using Fms.Research.Models;
using Fms.Shared.Infrastructure;
using Npgsql;

namespace Fms.Research.Data;

/// <summary>Pieces of SQL that several stores share. Queries call an output o.</summary>
internal static class ResearchSql
{
    private const string AcademicRoles = "('Dean','ViceDean','DepartmentHead','Lecturer')";

    internal const string Status = $"(CASE WHEN o.approved_at IS NOT NULL THEN '{OutputStatus.Approved}' ELSE o.status END)";

    /// <summary>The faculty of the declaring person checks and approves the output, and its approved numbers give the hours.</summary>
    internal static readonly string OutputFaculty = FacultyOf("o.declared_by");

    internal static readonly string InScope = $"""
        ({IsAuthor("author.lecturer_id=@me")} OR (@sees_others AND (
            (@scope_department IS NULL AND (@scope_faculty IS NULL OR {IsAuthor($"{FacultyOf("author.lecturer_id")}=@scope_faculty")}))
            OR {IsAuthor(BelongsTo("author.lecturer_id", "@scope_department"))})))
        """;

    internal static string IsAuthor(string condition) =>
        $"EXISTS (SELECT 1 FROM research_authors author WHERE author.output_id=o.id AND {condition})";

    /// <summary>The department that the school sent decides. Somebody without one belongs to the faculty of their oldest academic role.</summary>
    internal static string FacultyOf(string person) => $"""
        coalesce((SELECT workplace.faculty_id FROM users home JOIN departments workplace ON workplace.id=home.department_id WHERE home.id={person}),
            (SELECT held.faculty_id FROM assignments held WHERE held.user_id={person} AND held.role IN {AcademicRoles}
                ORDER BY held.created_at,held.id LIMIT 1))
        """;

    internal static string BelongsTo(string person, string department) => $"""
        (EXISTS (SELECT 1 FROM users home WHERE home.id={person} AND home.department_id={department})
            OR EXISTS (SELECT 1 FROM assignments held WHERE held.user_id={person} AND held.department_id={department}))
        """;

    internal static void AddScope(NpgsqlCommand command, ResearchScope scope)
    {
        command.Parameters.AddWithValue("me", scope.UserId);
        command.Parameters.AddWithValue("sees_others", scope.SeesOthers);
        Sql.AddId(command, "scope_faculty", scope.FacultyId);
        Sql.AddId(command, "scope_department", scope.DepartmentId);
    }

    /// <summary>The authors in the order in which they were linked, which also decides who gets the odd hundredths.</summary>
    internal static async Task<List<LinkedAuthor>> ReadAuthorsAsync(NpgsqlCommand command, Guid outputId, CancellationToken ct)
    {
        command.CommandText = "SELECT lecturer_id,author_role FROM research_authors WHERE output_id=@id ORDER BY created_at,lecturer_id";
        command.Parameters.AddWithValue("id", outputId);
        return await Sql.ReadAllAsync(command, reader => new LinkedAuthor(reader.GetGuid(0), reader.GetString(1)), ct);
    }

    internal static OutputContent ReadContent(NpgsqlDataReader reader, int first) => new(reader.GetInt16(first), reader.GetString(first + 1),
        reader.GetString(first + 2), Sql.ReadText(reader, first + 3), Sql.ReadText(reader, first + 4), reader.GetInt32(first + 5));

    internal const string ContentColumns = "o.academic_year,o.category,o.title,o.doi_or_code,o.issn_isbn,o.total_authors";
}
