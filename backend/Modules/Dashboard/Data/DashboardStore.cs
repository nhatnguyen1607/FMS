using System.Globalization;
using Fms.Accounts.Interfaces;
using Fms.Dashboard.Models;
using Fms.Faculties.Interfaces;
using Fms.Shared.Interfaces;
using Npgsql;
using NpgsqlTypes;

namespace Fms.Dashboard.Data;

internal sealed class DashboardStore(NpgsqlDataSource database, IFacultyDirectory faculties, IAccountDirectory accounts)
{
    private const string ScopedDepartments = """
        WITH scoped_departments AS (
            SELECT id, ordinal FROM unnest(@departments) WITH ORDINALITY AS department(id, ordinal)
            WHERE @department IS NULL OR id=@department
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

    internal async Task<Department[]> ReadDepartmentScopeAsync(Assignment active, CancellationToken ct)
    {
        var name = active.Role == "DepartmentHead" ? active.Department : null;
        if (active.Role == "DepartmentHead" && name is null) return [];
        return await faculties.ReadDepartmentsAsync(active.FacultyId, name, ct);
    }

    internal async Task<DashboardDepartment[]> VisibleDepartmentsAsync(ICurrentUser session, Department[] departments, CancellationToken ct)
    {
        if (session.Active!.Role != "Lecturer") return departments.Select(ToDashboardDepartment).ToArray();

        await using var command = Scoped(session, departments, """
            SELECT d.id FROM scoped_departments d
            WHERE EXISTS (SELECT 1 FROM fms_dashboard.period_metrics m WHERE m.department_id=d.id AND m.user_id=@user)
                OR EXISTS (SELECT 1 FROM fms_dashboard.warnings w WHERE w.department_id=d.id AND w.user_id=@user)
                OR EXISTS (SELECT 1 FROM fms_dashboard.course_outcomes c WHERE c.department_id=d.id AND c.instructor_id=@user)
            """);
        await using var rows = await command.ExecuteReaderAsync(ct);
        var visible = new HashSet<Guid>();
        while (await rows.ReadAsync(ct)) visible.Add(rows.GetGuid(0));
        return departments.Where(department => visible.Contains(department.Id)).Select(ToDashboardDepartment).ToArray();
    }

    private static DashboardDepartment ToDashboardDepartment(Department department) =>
        new(department.Id, department.Name, string.IsNullOrEmpty(department.ShortName) ? department.Name : department.ShortName);

    internal async Task<List<int>> YearsAsync(ICurrentUser session, Department[] departments, CancellationToken ct)
    {
        await using var command = Scoped(session, departments, $"""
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

    internal async Task<List<DashboardMetric>> MetricsAsync(ICurrentUser session, Department[] departments, DashboardFilter filter, CancellationToken ct)
    {
        await using var command = Scoped(session, departments, $"""
            SELECT d.id, m.metric, sum(m.numerator), sum(m.denominator), max(m.updated_at)
            FROM fms_dashboard.period_metrics m JOIN scoped_departments d ON d.id=m.department_id
            WHERE m.start_year=@year AND (@semester IS NULL OR m.semester=@semester) AND {MetricVisibility}
            GROUP BY d.id,d.ordinal,m.metric ORDER BY d.ordinal,m.metric
            """, filter);
        await using var rows = await command.ExecuteReaderAsync(ct);
        var names = departments.ToDictionary(department => department.Id, department => department.Name);
        var result = new List<DashboardMetric>();
        while (await rows.ReadAsync(ct))
        {
            var id = rows.GetGuid(0);
            result.Add(new(id, names[id], rows.GetString(1), rows.GetDecimal(2), rows.GetDecimal(3), rows.GetDateTime(4)));
        }
        return result;
    }

    internal async Task<List<DashboardWarning>> WarningsAsync(ICurrentUser session, Department[] departments, DashboardFilter filter, CancellationToken ct)
    {
        await using var command = Scoped(session, departments, $"""
            SELECT w.id::text,w.kind,w.severity,w.title,w.subject,w.department_id,w.occurred_at,w.current_value,w.threshold,w.description,NULL::uuid
            FROM fms_dashboard.warnings w JOIN scoped_departments d ON d.id=w.department_id
            WHERE w.start_year=@year AND (@semester IS NULL OR w.semester=@semester) AND w.resolved_at IS NULL AND {WarningVisibility}
            UNION ALL
            SELECT concat('quota:',m.department_id,':',m.user_id,':',m.start_year,':',m.semester),
                   'overQuota','attention','Giờ giảng vượt 150% định mức','',m.department_id,m.updated_at,
                   round(m.numerator * 100 / nullif(m.denominator,0),1)::text || '%', '150%', 'Đối chiếu số giờ giảng đã quy đổi với định mức trong kỳ.',m.user_id
            FROM fms_dashboard.period_metrics m JOIN scoped_departments d ON d.id=m.department_id
            WHERE m.start_year=@year AND (@semester IS NULL OR m.semester=@semester) AND m.metric='teaching_hours'
              AND {MetricVisibility} AND m.denominator > 0 AND m.numerator * 2 > m.denominator * 3
            UNION ALL
            SELECT concat('signature:',a.id),'signatureOverdue','urgent','Hồ sơ chờ ký quá 48 giờ',a.title,a.department_id,a.submitted_at + interval '48 hours',
                   floor(extract(epoch from (now() - a.submitted_at))/3600)::text || ' giờ', '48 giờ', 'Hồ sơ đang chờ xử lý quá thời hạn.',NULL::uuid
            FROM fms_dashboard.approvals a JOIN scoped_departments d ON d.id=a.department_id
            WHERE a.start_year=@year AND (@semester IS NULL OR a.semester=@semester) AND @user IS NULL
              AND (@portfolio='' OR a.portfolio=@portfolio) AND a.resolved_at IS NULL AND now() - a.submitted_at > interval '48 hours'
            UNION ALL
            SELECT concat('failure:',c.id),'highFailure','urgent','Tỷ lệ không đạt vượt 30%',concat(c.section_code,' · ',c.title),c.department_id,c.updated_at,
                   round(c.failed::numeric * 100 / nullif(c.total,0),1)::text || '%','30%','Đối chiếu kết quả học phần và xác định nguyên nhân tỷ lệ trượt cao.',NULL::uuid
            FROM fms_dashboard.course_outcomes c JOIN scoped_departments d ON d.id=c.department_id
            WHERE c.start_year=@year AND (@semester IS NULL OR c.semester=@semester) AND (@user IS NULL OR c.instructor_id=@user)
              AND @portfolio <> 'research' AND c.total > 0 AND c.failed::numeric * 10 > c.total::numeric * 3
            ORDER BY 3 DESC, 7 DESC, 1
            """, filter);
        var warnings = new List<(DashboardWarning Warning, Guid? AccountId)>();
        await using (var rows = await command.ExecuteReaderAsync(ct))
        {
            while (await rows.ReadAsync(ct))
            {
                var kind = rows.GetString(1);
                var current = rows.GetString(7);
                if ((kind is "overQuota" or "highFailure") && decimal.TryParse(current.TrimEnd('%'), CultureInfo.InvariantCulture, out var rate))
                    current = rate.ToString("0.#", Vietnamese) + "%";
                warnings.Add((new(rows.GetString(0), kind, rows.GetString(2), rows.GetString(3), rows.GetString(4), rows.GetGuid(5),
                    rows.GetDateTime(6), current, rows.GetString(8), rows.GetString(9)), rows.IsDBNull(10) ? null : rows.GetGuid(10)));
            }
        }

        var ids = warnings.Select(row => row.AccountId).OfType<Guid>().Distinct().ToArray();
        var names = await accounts.ReadNamesAsync(ids, ct);
        return warnings.Select(row => row.AccountId is { } id
            ? row.Warning with { Subject = names.GetValueOrDefault(id, "Không rõ tên") }
            : row.Warning).ToList();
    }

    internal async Task<List<DashboardApproval>> ApprovalsAsync(ICurrentUser session, Department[] departments, DashboardFilter filter, CancellationToken ct)
    {
        await using var command = Scoped(session, departments, """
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

    private NpgsqlCommand Scoped(ICurrentUser session, Department[] departments, string sql, DashboardFilter? filter = null)
    {
        var active = session.Active!;
        var command = database.CreateCommand(ScopedDepartments + "\n" + sql);
        command.Parameters.AddWithValue("departments", departments.Select(department => department.Id).ToArray());
        command.Parameters.AddWithValue("department", NpgsqlDbType.Uuid, (object?)filter?.DepartmentId ?? DBNull.Value);
        command.Parameters.AddWithValue("portfolio", active.Role == "ViceDean" ? active.Portfolio! : "");
        command.Parameters.AddWithValue("user", NpgsqlDbType.Uuid, active.Role == "Lecturer" ? session.Id : DBNull.Value);
        if (filter is not null)
        {
            command.Parameters.AddWithValue("year", filter.StartYear);
            command.Parameters.AddWithValue("semester", NpgsqlDbType.Integer, (object?)filter.Semester ?? DBNull.Value);
        }
        return command;
    }
}
