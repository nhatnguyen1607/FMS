using System.Globalization;
using Fms.Api.Features.Auth;
using Npgsql;
using NpgsqlTypes;

namespace Fms.Api.Features.Dashboard;

internal sealed record DashboardDepartment(Guid Id, string Name, string ShortName);
internal sealed record DashboardMetric(Guid DepartmentId, string DepartmentName, string Metric, decimal Numerator, decimal Denominator, DateTime UpdatedAt);
internal sealed record DashboardWarning(string Id, string Kind, string Severity, string Title, string Subject, Guid DepartmentId,
    DateTime OccurredAt, string Current, string Threshold, string Description);
internal sealed record DashboardApproval(Guid Id, string Title, string Category, string SubmittedBy, Guid DepartmentId,
    DateTime SubmittedAt, decimal DurationHours, string Description);
internal sealed record DashboardFilter(int StartYear, int? Semester, Guid? DepartmentId)
{
    public string AcademicYear => $"{StartYear}-{StartYear + 1}";
    public string SemesterCode => Semester?.ToString(CultureInfo.InvariantCulture) ?? "all";
}

internal sealed class DashboardStore(NpgsqlDataSource database)
{
    private const string ScopedDepartments = """
        WITH scoped_departments AS (
            SELECT id, name, short_name FROM fms_dashboard.departments
            WHERE faculty_id=@faculty AND (@role <> 'DepartmentHead' OR lower(name)=lower(btrim(@department_name)))
              AND (@department IS NULL OR id=@department)
        )
        """;
    private const string MetricVisibility = """
        (@user IS NULL OR m.user_id=@user)
        AND (@portfolio <> 'training' OR m.metric IN ('teaching_hours','on_time_graduation','student_warning'))
        AND (@portfolio <> 'research' OR m.metric IN ('research_hours','indexed_publications'))
        AND (m.metric <> 'indexed_publications' OR (@user IS NULL) = (m.user_id IS NULL))
        """;
    private const string WarningVisibility = """
        (@user IS NULL OR w.user_id=@user) AND (@portfolio='' OR w.portfolio=@portfolio)
        """;
    private static readonly CultureInfo Vietnamese = CultureInfo.GetCultureInfo("vi-VN");

    internal async Task<List<DashboardDepartment>> DepartmentsAsync(AccountSession session, CancellationToken ct)
    {
        await using var command = Scoped(session, """
            SELECT d.id,d.name,coalesce(nullif(d.short_name,''),d.name) FROM scoped_departments d
            WHERE @user IS NULL OR EXISTS (SELECT 1 FROM fms_dashboard.period_metrics m WHERE m.department_id=d.id AND m.user_id=@user)
                OR EXISTS (SELECT 1 FROM fms_dashboard.warnings w WHERE w.department_id=d.id AND w.user_id=@user)
                OR EXISTS (SELECT 1 FROM fms_dashboard.course_outcomes c WHERE c.department_id=d.id AND c.instructor_id=@user)
            ORDER BY d.name
            """);
        await using var rows = await command.ExecuteReaderAsync(ct);
        var result = new List<DashboardDepartment>();
        while (await rows.ReadAsync(ct)) result.Add(new(rows.GetGuid(0), rows.GetString(1), rows.GetString(2)));
        return result;
    }

    internal async Task<List<int>> YearsAsync(AccountSession session, CancellationToken ct)
    {
        await using var command = Scoped(session, $"""
            SELECT m.start_year FROM fms_dashboard.period_metrics m JOIN scoped_departments d ON d.id=m.department_id WHERE {MetricVisibility}
            UNION
            SELECT w.start_year FROM fms_dashboard.warnings w JOIN scoped_departments d ON d.id=w.department_id WHERE {WarningVisibility}
            UNION
            SELECT c.start_year FROM fms_dashboard.course_outcomes c JOIN scoped_departments d ON d.id=c.department_id
            WHERE (@user IS NULL OR c.instructor_id=@user) AND @portfolio <> 'research'
            UNION
            SELECT a.start_year FROM fms_dashboard.approvals a JOIN scoped_departments d ON d.id=a.department_id
            WHERE @user IS NULL AND (@portfolio='' OR a.portfolio=@portfolio)
            ORDER BY 1 DESC
            """);
        await using var rows = await command.ExecuteReaderAsync(ct);
        var result = new List<int>();
        while (await rows.ReadAsync(ct)) result.Add(rows.GetInt32(0));
        return result;
    }

    internal async Task<List<DashboardMetric>> MetricsAsync(AccountSession session, DashboardFilter filter, CancellationToken ct)
    {
        await using var command = Scoped(session, $"""
            SELECT d.id, d.name, m.metric, sum(m.numerator), sum(m.denominator), max(m.updated_at)
            FROM fms_dashboard.period_metrics m JOIN scoped_departments d ON d.id=m.department_id
            WHERE m.start_year=@year AND (@semester IS NULL OR m.semester=@semester) AND {MetricVisibility}
            GROUP BY d.id,d.name,m.metric ORDER BY d.name,m.metric
            """, filter);
        await using var rows = await command.ExecuteReaderAsync(ct);
        var result = new List<DashboardMetric>();
        while (await rows.ReadAsync(ct)) result.Add(new(rows.GetGuid(0), rows.GetString(1), rows.GetString(2), rows.GetDecimal(3), rows.GetDecimal(4), rows.GetDateTime(5)));
        return result;
    }

    internal async Task<List<DashboardWarning>> WarningsAsync(AccountSession session, DashboardFilter filter, CancellationToken ct)
    {
        await using var command = Scoped(session, $"""
            SELECT w.id::text,w.kind,w.severity,w.title,w.subject,w.department_id,w.occurred_at,w.current_value,w.threshold,w.description
            FROM fms_dashboard.warnings w JOIN scoped_departments d ON d.id=w.department_id
            WHERE w.start_year=@year AND (@semester IS NULL OR w.semester=@semester) AND w.resolved_at IS NULL AND {WarningVisibility}
            UNION ALL
            SELECT concat('quota:',m.department_id,':',m.user_id,':',m.start_year,':',m.semester),
                   'overQuota','attention','Giờ giảng vượt 150% định mức',u.name,m.department_id,m.updated_at,
                   round(m.numerator * 100 / nullif(m.denominator,0),1)::text || '%', '150%', 'Đối chiếu số giờ giảng đã quy đổi với định mức trong kỳ.'
            FROM fms_dashboard.period_metrics m JOIN scoped_departments d ON d.id=m.department_id JOIN fms_access.users u ON u.id=m.user_id
            WHERE m.start_year=@year AND (@semester IS NULL OR m.semester=@semester) AND m.metric='teaching_hours'
              AND {MetricVisibility} AND m.denominator > 0 AND m.numerator * 2 > m.denominator * 3
            UNION ALL
            SELECT concat('signature:',a.id),'signatureOverdue','urgent','Hồ sơ chờ ký quá 48 giờ',a.title,a.department_id,a.submitted_at + interval '48 hours',
                   floor(extract(epoch from (now() - a.submitted_at))/3600)::text || ' giờ', '48 giờ', 'Hồ sơ đang chờ xử lý quá thời hạn.'
            FROM fms_dashboard.approvals a JOIN scoped_departments d ON d.id=a.department_id
            WHERE a.start_year=@year AND (@semester IS NULL OR a.semester=@semester) AND @user IS NULL
              AND (@portfolio='' OR a.portfolio=@portfolio) AND a.resolved_at IS NULL AND now() - a.submitted_at > interval '48 hours'
            UNION ALL
            SELECT concat('failure:',c.id),'highFailure','urgent','Tỷ lệ không đạt vượt 30%',concat(c.section_code,' · ',c.title),c.department_id,c.updated_at,
                   round(c.failed::numeric * 100 / nullif(c.total,0),1)::text || '%','30%','Đối chiếu kết quả học phần và xác định nguyên nhân tỷ lệ trượt cao.'
            FROM fms_dashboard.course_outcomes c JOIN scoped_departments d ON d.id=c.department_id
            WHERE c.start_year=@year AND (@semester IS NULL OR c.semester=@semester) AND (@user IS NULL OR c.instructor_id=@user)
              AND @portfolio <> 'research' AND c.total > 0 AND c.failed::numeric * 10 > c.total::numeric * 3
            ORDER BY 3 DESC, 7 DESC, 1
            """, filter);
        await using var rows = await command.ExecuteReaderAsync(ct);
        var result = new List<DashboardWarning>();
        while (await rows.ReadAsync(ct))
        {
            var current = rows.GetString(7);
            if ((rows.GetString(1) is "overQuota" or "highFailure") && decimal.TryParse(current.TrimEnd('%'), CultureInfo.InvariantCulture, out var rate))
                current = rate.ToString("0.#", Vietnamese) + "%";
            result.Add(new(rows.GetString(0), rows.GetString(1), rows.GetString(2), rows.GetString(3), rows.GetString(4), rows.GetGuid(5),
                rows.GetDateTime(6), current, rows.GetString(8), rows.GetString(9)));
        }
        return result;
    }

    internal async Task<List<DashboardApproval>> ApprovalsAsync(AccountSession session, DashboardFilter filter, CancellationToken ct)
    {
        await using var command = Scoped(session, """
            SELECT a.id,a.title,a.category,a.submitted_by,a.department_id,a.submitted_at,
                   greatest(0,extract(epoch from (now()-a.submitted_at))/3600),a.description
            FROM fms_dashboard.approvals a JOIN scoped_departments d ON d.id=a.department_id
            WHERE a.start_year=@year AND (@semester IS NULL OR a.semester=@semester) AND a.resolved_at IS NULL
            ORDER BY a.submitted_at,a.id
            """, filter);
        await using var rows = await command.ExecuteReaderAsync(ct);
        var result = new List<DashboardApproval>();
        while (await rows.ReadAsync(ct)) result.Add(new(rows.GetGuid(0), rows.GetString(1), rows.GetString(2), rows.GetString(3), rows.GetGuid(4),
            rows.GetDateTime(5), rows.GetDecimal(6), rows.GetString(7)));
        return result;
    }

    private NpgsqlCommand Scoped(AccountSession session, string sql, DashboardFilter? filter = null)
    {
        var active = session.Active!;
        var command = database.CreateCommand(ScopedDepartments + "\n" + sql);
        command.Parameters.AddWithValue("faculty", active.FacultyId);
        command.Parameters.AddWithValue("role", active.Role);
        command.Parameters.AddWithValue("department_name", NpgsqlDbType.Text, (object?)active.Department ?? DBNull.Value);
        command.Parameters.AddWithValue("department", NpgsqlDbType.Uuid, (object?)filter?.DepartmentId ?? DBNull.Value);
        command.Parameters.AddWithValue("portfolio", active.Role == "ViceDean" ? active.Portfolio! : "");
        command.Parameters.AddWithValue("user", NpgsqlDbType.Uuid, active.Role == "Lecturer" ? session.Account.Id : DBNull.Value);
        if (filter is not null)
        {
            command.Parameters.AddWithValue("year", filter.StartYear);
            command.Parameters.AddWithValue("semester", NpgsqlDbType.Integer, (object?)filter.Semester ?? DBNull.Value);
        }
        return command;
    }
}
