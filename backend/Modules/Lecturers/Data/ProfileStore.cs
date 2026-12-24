using Fms.Lecturers.Models;
using Fms.Shared.Interfaces;
using Npgsql;
using NpgsqlTypes;

namespace Fms.Lecturers.Data;

/// <summary>Changes profiles. Callers check first that the person is a lecturer and that the change is allowed.</summary>
internal sealed class ProfileStore(NpgsqlDataSource database, IAuditLog audit)
{
    internal const string DuplicateQualification = "qualifications_once";

    internal async Task ChangeTitlesAsync(Guid userId, Titles titles, Actor actor, CancellationToken ct)
    {
        await using var connection = await database.OpenConnectionAsync(ct);
        await using var transaction = await BeginChangeAsync(connection, userId, ct);
        var old = (await FindProfileAsync(connection, transaction, userId, ct)).Titles;
        if (old == titles) return;

        await using var save = new NpgsqlCommand("""
            INSERT INTO lecturer_profiles (user_id, academic_rank, degree) VALUES (@user, @rank, @degree)
            ON CONFLICT (user_id) DO UPDATE
            SET academic_rank=EXCLUDED.academic_rank, degree=EXCLUDED.degree, updated_at = now()
            """, connection, transaction);
        save.Parameters.AddWithValue("user", userId);
        AddText(save, "rank", titles.AcademicRank);
        AddText(save, "degree", titles.Degree);
        await save.ExecuteNonQueryAsync(ct);

        await audit.RecordAsync(connection, transaction,
            new(actor, "lecturer.titles_changed", "lecturer_profiles", userId, old, titles), ct);
        await transaction.CommitAsync(ct);
    }

    internal async Task ChangeResearchAsync(Guid userId, string? researchInterests, Actor actor, CancellationToken ct)
    {
        await using var connection = await database.OpenConnectionAsync(ct);
        await using var transaction = await BeginChangeAsync(connection, userId, ct);
        var old = (await FindProfileAsync(connection, transaction, userId, ct)).ResearchInterests;
        if (old == researchInterests) return;

        await using var save = new NpgsqlCommand("""
            INSERT INTO lecturer_profiles (user_id, research_interests) VALUES (@user, @research)
            ON CONFLICT (user_id) DO UPDATE SET research_interests=EXCLUDED.research_interests, updated_at = now()
            """, connection, transaction);
        save.Parameters.AddWithValue("user", userId);
        AddText(save, "research", researchInterests);
        await save.ExecuteNonQueryAsync(ct);

        await audit.RecordAsync(connection, transaction, new(actor, "lecturer.research_changed", "lecturer_profiles", userId,
            new { researchInterests = old }, new { researchInterests }), ct);
        await transaction.CommitAsync(ct);
    }

    internal async Task<Qualification> AddQualificationAsync(Guid userId, QualificationContent content, Actor actor, CancellationToken ct)
    {
        await using var connection = await database.OpenConnectionAsync(ct);
        await using var transaction = await BeginChangeAsync(connection, userId, ct);
        await using var insert = new NpgsqlCommand("""
            INSERT INTO lecturer_qualifications (user_id, kind, title, field_of_study, issuer, issued_year)
            VALUES (@user, @kind, @title, @field, @issuer, @year) RETURNING id
            """, connection, transaction);
        insert.Parameters.AddWithValue("user", userId);
        AddContent(insert, content);
        var id = (Guid)(await insert.ExecuteScalarAsync(ct))!;

        await audit.RecordAsync(connection, transaction,
            new(actor, "qualification.created", "lecturer_qualifications", id, null, Describe(userId, content)), ct);
        await transaction.CommitAsync(ct);
        return new(id, content);
    }

    /// <summary>Returns null when this person has no such qualification.</summary>
    internal async Task<Qualification?> ChangeQualificationAsync(Guid userId, Guid id, QualificationContent content,
        Actor actor, CancellationToken ct)
    {
        await using var connection = await database.OpenConnectionAsync(ct);
        await using var transaction = await BeginChangeAsync(connection, userId, ct);
        if (await FindQualificationAsync(connection, transaction, userId, id, ct) is not { } old) return null;
        if (old == content) return new(id, content);

        await using var update = new NpgsqlCommand("""
            UPDATE lecturer_qualifications
            SET kind=@kind, title=@title, field_of_study=@field, issuer=@issuer, issued_year=@year, updated_at = now()
            WHERE id=@id
            """, connection, transaction);
        update.Parameters.AddWithValue("id", id);
        AddContent(update, content);
        await update.ExecuteNonQueryAsync(ct);

        await audit.RecordAsync(connection, transaction, new(actor, "qualification.updated", "lecturer_qualifications", id,
            Describe(userId, old), Describe(userId, content)), ct);
        await transaction.CommitAsync(ct);
        return new(id, content);
    }

    /// <summary>Returns false when this person has no such qualification.</summary>
    internal async Task<bool> DeleteQualificationAsync(Guid userId, Guid id, Actor actor, CancellationToken ct)
    {
        await using var connection = await database.OpenConnectionAsync(ct);
        await using var transaction = await BeginChangeAsync(connection, userId, ct);
        if (await FindQualificationAsync(connection, transaction, userId, id, ct) is not { } old) return false;

        await using var delete = new NpgsqlCommand("DELETE FROM lecturer_qualifications WHERE id=@id", connection, transaction);
        delete.Parameters.AddWithValue("id", id);
        await delete.ExecuteNonQueryAsync(ct);

        await audit.RecordAsync(connection, transaction,
            new(actor, "qualification.deleted", "lecturer_qualifications", id, Describe(userId, old), null), ct);
        await transaction.CommitAsync(ct);
        return true;
    }

    /// <summary>Starts a transaction that waits for other changes to the same profile.</summary>
    private static async Task<NpgsqlTransaction> BeginChangeAsync(NpgsqlConnection connection, Guid userId, CancellationToken ct)
    {
        var transaction = await connection.BeginTransactionAsync(ct);
        // An advisory lock works before the profile row exists and does not lock users, which another module owns.
        // Each change takes only this one, and takes it first, so parallel changes cannot deadlock.
        await using var command = new NpgsqlCommand(
            "SELECT pg_advisory_xact_lock(hashtextextended('lecturer_profiles/' || @user::text, 0))", connection, transaction);
        command.Parameters.AddWithValue("user", userId);
        await command.ExecuteNonQueryAsync(ct);
        return transaction;
    }

    private static async Task<(Titles Titles, string? ResearchInterests)> FindProfileAsync(NpgsqlConnection connection,
        NpgsqlTransaction transaction, Guid userId, CancellationToken ct)
    {
        await using var command = new NpgsqlCommand(
            "SELECT academic_rank,degree,research_interests FROM lecturer_profiles WHERE user_id=@user", connection, transaction);
        command.Parameters.AddWithValue("user", userId);
        await using var reader = await command.ExecuteReaderAsync(ct);
        return await reader.ReadAsync(ct)
            ? (new(ReadText(reader, 0), ReadText(reader, 1)), ReadText(reader, 2))
            : (new(null, null), null);
    }

    private static async Task<QualificationContent?> FindQualificationAsync(NpgsqlConnection connection,
        NpgsqlTransaction transaction, Guid userId, Guid id, CancellationToken ct)
    {
        await using var command = new NpgsqlCommand("""
            SELECT kind,title,field_of_study,issuer,issued_year FROM lecturer_qualifications WHERE id=@id AND user_id=@user
            """, connection, transaction);
        command.Parameters.AddWithValue("id", id);
        command.Parameters.AddWithValue("user", userId);
        await using var reader = await command.ExecuteReaderAsync(ct);
        return await reader.ReadAsync(ct)
            ? new(reader.GetString(0), reader.GetString(1), ReadText(reader, 2), reader.GetString(3), reader.GetInt16(4))
            : null;
    }

    private static object Describe(Guid userId, QualificationContent content) =>
        new { userId, content.Kind, content.Title, content.FieldOfStudy, content.Issuer, content.IssuedYear };

    private static void AddContent(NpgsqlCommand command, QualificationContent content)
    {
        command.Parameters.AddWithValue("kind", content.Kind);
        command.Parameters.AddWithValue("title", content.Title);
        AddText(command, "field", content.FieldOfStudy);
        command.Parameters.AddWithValue("issuer", content.Issuer);
        command.Parameters.AddWithValue("year", content.IssuedYear);
    }

    private static void AddText(NpgsqlCommand command, string name, string? value) =>
        command.Parameters.AddWithValue(name, NpgsqlDbType.Text, (object?)value ?? DBNull.Value);

    private static string? ReadText(NpgsqlDataReader reader, int index) => reader.IsDBNull(index) ? null : reader.GetString(index);
}
