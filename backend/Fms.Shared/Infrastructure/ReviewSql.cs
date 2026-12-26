namespace Fms.Shared.Infrastructure;

public static class ReviewSql
{
    public const string Cutoff = "now() - interval '48 hours'";

    public static string LatestSubmission(string table, string action, string id) => $"""
        LEFT JOIN LATERAL (SELECT sender.full_name,l.created_at FROM audit_logs l JOIN users sender ON sender.id=l.user_id
            WHERE l.record_type='{table}' AND l.record_id={id} AND l.action='{action}'
            ORDER BY l.created_at DESC LIMIT 1) submission ON true
        """;
}
