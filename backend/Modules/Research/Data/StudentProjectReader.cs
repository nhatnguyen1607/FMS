using Fms.Research.Models;
using Fms.Shared.Infrastructure;
using Npgsql;

namespace Fms.Research.Data;

internal sealed class StudentProjectReader(NpgsqlDataSource database) : ProposalReader(database, ProposalSql.Projects)
{
    private const string Overdue = "(p.status='IN_PROGRESS' AND p.due_on<p.today)";
    private const string Student = "'id',s.id,'name',s.full_name,'code',s.student_code";
    private const string Members = "FROM student_project_members m JOIN students s ON s.id=m.student_id";
    private const string Correction = "l.record_type='student_projects' AND l.action='student_project.corrected'";
    private const string ReplacedMinutes = "nullif(l.old_value->>'fileId',l.new_value->>'fileId')::uuid";
    private const string Search = "(s.full_name ILIKE @search OR s.student_code ILIKE @search)";

    protected override string Item => $"""
        'title',p.title,'academicYear',p.academic_year,'dueOn',p.due_on,'overdue',{Overdue},
        'supervisor',jsonb_build_object('id',u.id,'name',u.full_name),
        'department',CASE WHEN d.id IS NOT NULL THEN jsonb_build_object('id',d.id,'name',d.name) END,
        'leader',(SELECT jsonb_build_object({Student}) {Members} WHERE m.project_id=p.id AND m.is_leader),
        'memberCount',(SELECT count(*) FROM student_project_members WHERE project_id=p.id)
        """;

    protected override string Joins => "JOIN users u ON u.id=p.supervisor_id LEFT JOIN departments d ON d.id=u.department_id";
    protected override string Details => $"""
        'createdAt',p.created_at,'reportFile',{FileName("report_file_id")},'minutesFile',{FileName("minutes_file_id")},
        'members',(SELECT jsonb_agg(jsonb_build_object({Student},'className',c.code,'isLeader',m.is_leader)
            ORDER BY m.is_leader DESC,s.full_name,s.student_code) {Members}
            LEFT JOIN student_classes c ON c.id=s.class_id WHERE m.project_id=p.id),
        'corrections',(SELECT coalesce(jsonb_agg(jsonb_build_object('id',l.id,'correctedAt',l.created_at,'correctedBy',person.full_name,
                'before',l.old_value->>'state','after',l.new_value->>'state','reason',l.new_value->>'correctionReason',
                'replacedMinutes',CASE WHEN old_minutes.id IS NOT NULL THEN jsonb_build_object('name',old_minutes.file_name) END)
                ORDER BY l.created_at DESC,l.id DESC),'[]')
            FROM audit_logs l LEFT JOIN users person ON person.id=l.user_id
            LEFT JOIN files old_minutes ON {ReplacedMinutes}=old_minutes.id
            WHERE {Correction} AND l.record_id=p.id)
        """;

    protected override string Filters => $"""
        (@year IS NULL OR p.academic_year=@year) AND (NOT @mine OR p.supervisor_id=@me)
        AND (@department IS NULL OR {ResearchSql.BelongsTo("p.supervisor_id", "@department")})
        AND (@search IS NULL OR p.title ILIKE @search OR EXISTS (SELECT 1 FROM users WHERE id=p.supervisor_id AND full_name ILIKE @search)
            OR EXISTS (SELECT 1 {Members} WHERE m.project_id=p.id AND {Search}))
        """;
    protected override string Match => $"""
        ({ProposalSql.Matches} OR (@state='FINISHED' AND p.status='FINISHED')) AND (NOT @overdue OR {Overdue})
        """;
    protected override string Order => "CASE WHEN p.status<>'FINISHED' THEN p.due_on END NULLS LAST";
    protected override string Counts => $"""
        'inProgress',count(*) FILTER (WHERE state='IN_PROGRESS'),'submitted',count(*) FILTER (WHERE state='SUBMITTED'),
        'finished',count(*) FILTER (WHERE status='FINISHED'),'overdue',count(*) FILTER (WHERE {Overdue})
        """;

    /// <summary>The group keeps to the faculty of its project, also after the supervisor moved to another one.</summary>
    internal static async Task<Guid?> OwnFacultyAsync(NpgsqlDataSource source, ResearchScope scope, Guid project, CancellationToken ct)
    {
        await using var command = source.CreateCommand("SELECT faculty_id FROM student_projects WHERE id=@project AND supervisor_id=@me");
        command.Parameters.AddWithValue("project", project);
        command.Parameters.AddWithValue("me", scope.UserId);
        return await command.ExecuteScalarAsync(ct) as Guid?;
    }

    /// <summary>The minutes that a correction replaced, for whoever may read the project.</summary>
    internal static async Task<Guid?> ReplacedMinutesAsync(NpgsqlDataSource source, ResearchScope scope, Guid project, Guid correction,
        CancellationToken ct)
    {
        await using var command = source.CreateCommand($"""
            SELECT {ReplacedMinutes} FROM student_projects p JOIN audit_logs l ON {Correction} AND l.record_id=p.id
            WHERE p.id=@project AND l.id=@correction AND {ProposalSql.Projects.Visible}
            """);
        ProposalSql.Add(command, scope);
        command.Parameters.AddWithValue("project", project);
        command.Parameters.AddWithValue("correction", correction);
        return await command.ExecuteScalarAsync(ct) as Guid?;
    }

    internal static async Task<object> StudentsAsync(NpgsqlDataSource source, Guid faculty, string? search, CancellationToken ct)
    {
        await using var command = source.CreateCommand($"""
            SELECT s.id,s.student_code,s.full_name FROM students s WHERE s.faculty_id=@faculty AND s.{StudentSql.Studying}
                AND (@search IS NULL OR {Search}) ORDER BY s.full_name,s.student_code LIMIT 20
            """);
        Sql.AddSearch(command, search);
        command.Parameters.AddWithValue("faculty", faculty);
        return await Sql.ReadAllAsync(command, row => new { id = row.GetGuid(0), code = row.GetString(1), name = row.GetString(2) }, ct);
    }
}
