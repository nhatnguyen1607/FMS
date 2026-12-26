using Fms.Research.Models;
using Fms.Shared.Infrastructure;
using Npgsql;

namespace Fms.Research.Data;

internal sealed record ProposalSql(string Table, string Owner, string Editor, string Visible, string FinalState, string Date, string ApprovedStatus)
{
    internal static readonly ProposalSql Projects = new("student_projects", "supervisor_id", "p.supervisor_id",
        $"""
        (p.supervisor_id=@me OR (@sees_others AND (@scope_faculty IS NULL OR p.faculty_id=@scope_faculty)
            AND (@scope_department IS NULL OR {ResearchSql.BelongsTo("p.supervisor_id", "@scope_department")})))
        """, "coalesce(p.result,p.status)", "NULL::date", "IN_PROGRESS");

    internal static readonly ProposalSql Conferences = new("conferences", "created_by", "coalesce(p.edited_by,p.created_by)",
        "(@scope_faculty IS NULL OR p.faculty_id=@scope_faculty) AND (@plans OR p.status='APPROVED')",
        "p.status", "p.held_on", "APPROVED");

    internal const string ViceDeans = "role='ViceDean' AND portfolio='research'";
    internal const string Active = "user_id IN (SELECT id FROM users WHERE status='ACTIVE')";
    internal const string Waiting = "state IN ('ENDORSING','APPROVING')";
    internal const string Matches = "(@state IS NULL OR state=@state OR (@state='WAITING' AND " + Waiting + "))";
    internal const string Decision = "(owner_id<>@me AND editor_id<>@me AND state=ANY(@decisions))";
    internal const string Facts = "p.id,p.faculty_id,p.owner_id,p.editor_id,p.state,p.endorsed_at IS NOT NULL,p.today,p.event_day,p.updated_at";
    internal const string Reviewers = """
        LEFT JOIN users reviewer ON reviewer.id=p.endorsed_by AND p.endorsed_at IS DISTINCT FROM p.approved_at
        LEFT JOIN users approver ON approver.id=p.approved_by
        """;

    /// <summary>Has one place for the state, so lists, details and locked changes always agree.</summary>
    internal string Source => $"""
        WITH vice_deans AS MATERIALIZED (SELECT user_id,faculty_id FROM assignments WHERE {ViceDeans} AND {Active}),
        proposals AS (
            SELECT p.*,p.{Owner} AS owner_id,{Editor} AS editor_id,{VietnamDate.Today} AS today,{Date} AS event_day,
                CASE WHEN p.status<>'PROPOSED' THEN {FinalState}
                    WHEN p.return_reason IS NOT NULL THEN 'RETURNED'
                    WHEN p.endorsed_at IS NULL AND EXISTS (
                        SELECT 1 FROM vice_deans v WHERE v.faculty_id=p.faculty_id AND v.user_id<>p.{Owner} AND v.user_id<>{Editor}) THEN 'ENDORSING'
                    ELSE 'APPROVING' END AS state
            FROM {Table} p WHERE {Visible})
        """;

    internal static Proposal Read(NpgsqlDataReader row) => new(row.GetGuid(0), row.GetGuid(1), row.GetGuid(2),
        row.GetGuid(3), row.GetString(4), row.GetBoolean(5), row.GetFieldValue<DateOnly>(6), Sql.ReadValue<DateOnly>(row, 7),
        row.GetFieldValue<DateTimeOffset>(8));

    internal static void Add(NpgsqlCommand command, ResearchScope scope)
    {
        ResearchSql.AddScope(command, scope);
        command.Parameters.AddWithValue("plans", scope.SeesPlans);
        command.Parameters.AddWithValue("decisions", Proposal.Decisions(scope));
    }
}
