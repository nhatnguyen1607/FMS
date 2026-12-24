using System.Globalization;
using Fms.Dashboard.Data;
using Fms.Dashboard.Models;
using Fms.Faculties.Interfaces;
using Fms.Shared.Interfaces;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using static Fms.Shared.Http.ApiResponses;

namespace Fms.Dashboard.Endpoints;

internal static class ScopedDashboard
{
    internal record DashboardQuery(string? AcademicYear, string? Semester, string? DepartmentId, Guid? ScopeAssignmentId);
    internal record ReportRequest(string? Template, string? Format, DashboardQuery? Filters);
    private record Progress(decimal Completed, decimal Target);
    private record Rate(decimal Count, decimal Total);
    private record Workload(string Id, string Name, Progress? TeachingHours, Progress? ResearchHours);

    internal static void MapScopedDashboard(this IEndpointRouteBuilder routes)
    {
        var api = routes.MapGroup("/api/v1/dashboard").RequireAuthorization();
        api.AddEndpointFilter(async (context, next) =>
        {
            context.HttpContext.Response.Headers.CacheControl = "no-store";
            return await next(context);
        });

        api.MapGet("/summary", async (HttpContext http, [AsParameters] DashboardQuery query, DashboardStore store, CancellationToken ct) =>
        {
            if (Session(http) is not { } session) return Results.Forbid();
            var active = session.Active!;
            if (ScopeChanged(query, active)) return Results.Conflict();
            var now = DateTimeOffset.UtcNow.ToOffset(TimeSpan.FromHours(7));
            var currentYear = now.Month >= 8 ? now.Year : now.Year - 1;
            var currentSemester = now.Month is >= 2 and <= 7 ? "2" : "1";
            if (active.Role == "Admin")
            {
                if (query.DepartmentId is not null) return Results.Forbid();
                if (Parse(query, currentYear, currentSemester) is not { } operationsFilter) return Results.BadRequest();
                return Results.Ok(new
                {
                    scope = Scope(active), filters = PublicFilter(operationsFilter, active), academicYears = new[] { YearLabel(currentYear) },
                    departments = Array.Empty<DashboardDepartment>(), updatedAt = (DateTime?)null,
                    permissions = new { viewApprovals = false, exportReports = false }, kind = "operations",
                    metrics = new { apiStatus = "operational", lastSyncAt = (DateTime?)null },
                });
            }

            var departmentScope = await store.ReadDepartmentScopeAsync(active, ct);
            var years = await store.YearsAsync(session, departmentScope, ct);
            var defaultYear = years.Count == 0 || years.Contains(currentYear) ? currentYear : years[0];
            var defaultSemester = years.Count == 0 ? currentSemester : "all";
            if (Parse(query, defaultYear, defaultSemester) is not { } filter) return Results.BadRequest();
            var departments = await store.VisibleDepartmentsAsync(session, departmentScope, ct);
            if (filter.DepartmentId is { } id && departments.All(d => d.Id != id)) return Results.Forbid();
            var rows = await store.MetricsAsync(session, departmentScope, filter, ct);
            return Results.Ok(new
            {
                scope = Scope(active), filters = PublicFilter(filter, active),
                academicYears = years.Append(currentYear).Append(filter.StartYear).Distinct().OrderDescending().Select(YearLabel),
                departments, updatedAt = rows.Select(row => (DateTime?)row.UpdatedAt).Max(),
                permissions = new { viewApprovals = active.Role == "Dean", exportReports = CanExport(active.Role) },
                kind = "academic", metrics = new
                {
                    teachingHours = Total(rows, "teaching_hours"),
                    indexedPublications = Total(rows, "indexed_publications"),
                    onTimeGraduation = Share(rows, "on_time_graduation"),
                    studentWarning = Share(rows, "student_warning"),
                },
            });
        });

        api.MapGet("/workload-by-department", (HttpContext http, [AsParameters] DashboardQuery query, DashboardStore store, CancellationToken ct) =>
            ReadAcademic(http, store, query, ct, async (session, departments, filter) =>
                WorkloadRows(session, await store.MetricsAsync(session, departments, filter, ct))));
        api.MapGet("/early-warnings", (HttpContext http, [AsParameters] DashboardQuery query, DashboardStore store, CancellationToken ct) =>
            ReadAcademic(http, store, query, ct, (session, departments, filter) => store.WarningsAsync(session, departments, filter, ct)));
        api.MapGet("/pending-approvals", (HttpContext http, [AsParameters] DashboardQuery query, DashboardStore store, CancellationToken ct) =>
            ReadAcademic(http, store, query, ct, (session, departments, filter) => store.ApprovalsAsync(session, departments, filter, ct), role => role == "Dean"));

        routes.MapPost("/api/v1/reports/generate", async (HttpContext http, ReportRequest request, DashboardStore store, CancellationToken ct) =>
        {
            http.Response.Headers.CacheControl = "no-store";
            if (!IsAppRequest(http)) return Results.BadRequest();
            if (request.Template != "accreditation" || request.Format is not ("xlsx" or "pdf") || request.Filters is null) return Results.BadRequest();
            return await ReadAcademic(http, store, request.Filters, ct, async (session, departments, filter) =>
            {
                var metrics = await store.MetricsAsync(session, departments, filter, ct);
                var warnings = await store.WarningsAsync(session, departments, filter, ct);
                var selected = departments.FirstOrDefault(item => item.Id == filter.DepartmentId);
                var scope = ScopeLabel(session.Active!);
                var semester = filter.Semester is { } term ? $"Học kỳ {term}" : "Cả năm";
                var updated = metrics.Select(row => (DateTime?)row.UpdatedAt).Max();
                var updatedLabel = updated is { } date ? $" · Cập nhật {date.AddHours(7):dd/MM/yyyy HH:mm}" : "";
                var subtitle = $"{scope}{(selected is not null ? $" · {selected.Name}" : "")} · {filter.AcademicYear} · {semester}{updatedLabel}";
                var sheet = new { title = "Báo cáo phục vụ kiểm định", subtitle, rows = ReportRows(session, metrics, warnings) };
                return new
                {
                    id = Guid.NewGuid(), format = request.Format, status = "ready",
                    artifact = new { kind = request.Format == "xlsx" ? "spreadsheet" : "print", fileName = $"fms-{filter.AcademicYear}-{filter.SemesterCode}.{request.Format}", sheet },
                };
            }, CanExport);
        }).RequireAuthorization();
    }

    private static async Task<IResult> ReadAcademic<T>(HttpContext http, DashboardStore store, DashboardQuery query, CancellationToken ct,
        Func<ICurrentUser, Department[], DashboardFilter, Task<T>> read, Func<string, bool>? roleAllowed = null)
    {
        if (Session(http) is not { Active: { } active } session || active.Role == "Admin" || roleAllowed?.Invoke(active.Role) == false)
            return Results.Forbid();
        if (ScopeChanged(query, active)) return Results.Conflict();
        if (Parse(query, null, null) is not { } filter) return Results.BadRequest();
        var departments = await store.ReadDepartmentScopeAsync(active, ct);
        if (filter.DepartmentId is { } id && (await store.VisibleDepartmentsAsync(session, departments, ct)).All(d => d.Id != id))
            return Results.Forbid();
        return Results.Ok(await read(session, departments, filter));
    }

    private static ICurrentUser? Session(HttpContext http)
    {
        var session = http.Features.Get<ICurrentUser>();
        return session?.Active is { } active && (active.Role != "ViceDean" || active.Portfolio is "training" or "research") ? session : null;
    }

    private static DashboardFilter? Parse(DashboardQuery query, int? defaultYear, string? defaultSemester)
    {
        var year = defaultYear;
        if (query.AcademicYear is { } value)
        {
            if (value.Length != 9 || !int.TryParse(value.AsSpan(0, 4), NumberStyles.None, CultureInfo.InvariantCulture, out var start)
                || start is < 1900 or > 9998 || value != YearLabel(start)) return null;
            year = start;
        }
        var semester = query.Semester ?? defaultSemester;
        if (year is null || semester is not ("all" or "1" or "2")) return null;
        Guid? department = null;
        if (query.DepartmentId is not null)
        {
            if (!Guid.TryParse(query.DepartmentId, out var id)) return null;
            department = id;
        }
        return new(year.Value, semester == "all" ? null : int.Parse(semester, CultureInfo.InvariantCulture), department);
    }

    private static object Scope(Assignment active) => new
    {
        active.Role, active.Portfolio, label = ScopeLabel(active),
        kind = active.Role switch { "ViceDean" => "portfolio", "DepartmentHead" => "department", "Lecturer" => "personal", "Admin" => "system", _ => "faculty" },
    };

    private static string ScopeLabel(Assignment active) =>
        (active.Department ?? (active.Portfolio switch { "training" => "Đào tạo", "research" => "Nghiên cứu", _ => null })) is { } area
            ? $"{active.FacultyName} · {area}" : active.FacultyName;

    private static object PublicFilter(DashboardFilter filter, Assignment active) => new
    { filter.AcademicYear, semester = filter.SemesterCode, filter.DepartmentId, scopeAssignmentId = active.Id };
    private static bool ScopeChanged(DashboardQuery query, Assignment active) => query.ScopeAssignmentId is { } id && id != active.Id;
    private static string YearLabel(int start) => $"{start}-{start + 1}";
    private static bool CanExport(string role) => role is "Dean" or "ViceDean" or "Secretary";

    private static Progress? Total(IEnumerable<DashboardMetric> rows, string key)
    {
        var values = rows.Where(row => row.Metric == key).ToList();
        return values.Count == 0 ? null : new(values.Sum(row => row.Numerator), values.Sum(row => row.Denominator));
    }

    private static Rate? Share(IEnumerable<DashboardMetric> rows, string key) =>
        Total(rows, key) is { } pair ? new(pair.Completed, pair.Target) : null;

    private static List<Workload> WorkloadRows(ICurrentUser session, List<DashboardMetric> rows)
    {
        var hours = rows.Where(row => row.Metric is "teaching_hours" or "research_hours").ToList();
        if (hours.Count == 0) return [];
        if (session.Active!.Role == "Lecturer")
            return [new(session.Id.ToString(), session.Name, Total(hours, "teaching_hours"), Total(hours, "research_hours"))];
        return hours.GroupBy(row => new { row.DepartmentId, row.DepartmentName })
            .Select(group => new Workload(group.Key.DepartmentId.ToString(), group.Key.DepartmentName, Total(group, "teaching_hours"), Total(group, "research_hours"))).ToList();
    }

    private static List<object?[]> ReportRows(ICurrentUser session, List<DashboardMetric> metrics, List<DashboardWarning> warnings)
    {
        List<object?[]> rows = [["Chỉ số", "Thực hiện", "Mục tiêu hoặc tổng số"]];
        foreach (var (key, label) in new[] { ("teaching_hours", "Giờ giảng"), ("indexed_publications", "Bài ISI/Scopus"),
            ("on_time_graduation", "Tốt nghiệp đúng hạn"), ("student_warning", "Cảnh báo học vụ") })
            if (Total(metrics, key) is { } total) rows.Add([label, total.Completed, total.Target]);
        var workload = WorkloadRows(session, metrics);
        if (workload.Count > 0)
        {
            rows.Add([]);
            rows.Add(["Bộ môn", "Giờ giảng", "Định mức giảng", "Giờ nghiên cứu", "Định mức nghiên cứu"]);
            rows.AddRange(workload.Select(row => new object?[] { row.Name, row.TeachingHours?.Completed, row.TeachingHours?.Target, row.ResearchHours?.Completed, row.ResearchHours?.Target }));
        }
        if (warnings.Count > 0)
        {
            rows.Add([]);
            rows.Add(["Cảnh báo sớm", "Đối tượng", "Giá trị", "Ngưỡng"]);
            rows.AddRange(warnings.Select(item => new object?[] { item.Title, item.Subject, item.Current, item.Threshold }));
        }
        if (rows.Count == 1) rows.Add(["Chưa có dữ liệu trong phạm vi đã chọn."]);
        return rows;
    }
}
