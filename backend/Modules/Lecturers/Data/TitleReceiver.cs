using Fms.Lecturers.Models;
using Fms.Shared.Interfaces;
using NpgsqlTypes;

namespace Fms.Lecturers.Data;

/// <summary>Saves the academic rank and degree that the school sent. Never touches research interests or qualifications.</summary>
internal sealed class TitleReceiver(IAuditLog audit)
{
    internal async Task ReceiveAsync(SchoolDelivery delivery, CancellationToken ct)
    {
        foreach (var lecturer in delivery.Data.Lecturers)
            await SaveAsync(delivery, lecturer.StaffCode, new(lecturer.AcademicRank, lecturer.Degree), ct);
    }

    private async Task SaveAsync(SchoolDelivery delivery, string staffCode, Titles titles, CancellationToken ct)
    {
        var (userId, old) = await FindAsync(delivery, staffCode, ct);
        if (old == titles) return;

        await using var save = delivery.CreateCommand("""
            INSERT INTO lecturer_profiles (user_id, academic_rank, degree) VALUES (@user, @rank, @degree)
            ON CONFLICT (user_id) DO UPDATE
            SET academic_rank=EXCLUDED.academic_rank, degree=EXCLUDED.degree, updated_at = now()
            """);
        save.Parameters.AddWithValue("user", userId);
        save.Parameters.AddWithValue("rank", NpgsqlDbType.Text, (object?)titles.AcademicRank ?? DBNull.Value);
        save.Parameters.AddWithValue("degree", NpgsqlDbType.Text, (object?)titles.Degree ?? DBNull.Value);
        await save.ExecuteNonQueryAsync(ct);
        await audit.RecordAsync(delivery.Connection, delivery.Transaction,
            new(Actor.System, "lecturer.titles_received", "lecturer_profiles", userId, old, titles), ct);
    }

    /// <summary>The person exists, because Accounts saved the same row before.</summary>
    private static async Task<(Guid UserId, Titles Titles)> FindAsync(SchoolDelivery delivery, string staffCode, CancellationToken ct)
    {
        await using var command = delivery.CreateCommand("""
            SELECT u.id,p.academic_rank,p.degree FROM users u LEFT JOIN lecturer_profiles p ON p.user_id=u.id WHERE u.staff_code=@code
            """);
        command.Parameters.AddWithValue("code", staffCode);
        await using var reader = await command.ExecuteReaderAsync(ct);
        await reader.ReadAsync(ct);
        return (reader.GetGuid(0), new(reader.IsDBNull(1) ? null : reader.GetString(1), reader.IsDBNull(2) ? null : reader.GetString(2)));
    }
}
