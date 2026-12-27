using Fms.Lecturers.Interfaces;
using Fms.Research.Models;
using Fms.Shared.Infrastructure;
using Npgsql;

namespace Fms.Research.Data;

/// <summary>Pieces of SQL that several stores share. Queries call an output o.</summary>
internal static class ResearchSql
{
    internal const string Status = $"(CASE WHEN o.approved_at IS NOT NULL THEN '{OutputStatus.Approved}' ELSE o.status END)";

    /// <summary>The faculty of the declaring person checks and approves the output, and its approved numbers give the hours.</summary>
    internal static readonly string OutputFaculty = HomeFaculty.Of("o.declared_by");

    internal static readonly string InScope = $"""
        ({IsAuthor("author.lecturer_id=@me")} OR (@sees_others AND (
            (@scope_department IS NULL AND (@scope_faculty IS NULL OR {IsAuthor($"{HomeFaculty.Of("author.lecturer_id")}=@scope_faculty")}))
            OR {IsAuthor(BelongsTo("author.lecturer_id", "@scope_department"))})))
        """;

    internal static string IsAuthor(string condition) =>
        $"EXISTS (SELECT 1 FROM research_authors author WHERE author.output_id=o.id AND author.confirmed_at IS NOT NULL AND {condition})";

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
        command.CommandText = "SELECT lecturer_id,author_role FROM research_authors WHERE output_id=@id AND confirmed_at IS NOT NULL ORDER BY confirmed_at,lecturer_id";
        command.Parameters.AddWithValue("id", outputId);
        return await Sql.ReadAllAsync(command, reader => new LinkedAuthor(reader.GetGuid(0), reader.GetString(1)), ct);
    }

    internal static OutputContent ReadContent(NpgsqlDataReader reader, int first) => new(reader.GetInt16(first), reader.GetString(first + 1),
        reader.GetString(first + 2), Sql.ReadText(reader, first + 3), Sql.ReadText(reader, first + 4), reader.GetInt32(first + 5));

    internal const string ContentColumns = "o.academic_year,o.category,o.title,o.doi_or_code,o.issn_isbn,o.total_authors";
}
