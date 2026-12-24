# Dashboard

## Purpose

Serve scoped dashboard metrics, warnings, pending approvals and accreditation reports.

## Data

- Schema `fms_dashboard` contains `period_metrics`, `warnings`, `course_outcomes` and `approvals`.

## Permissions

| Active role | May read | May generate reports |
| --- | --- | --- |
| Dean | Faculty data including pending approvals | Yes |
| ViceDean | Faculty data for the active portfolio | Yes |
| DepartmentHead | Assigned department | |
| Lecturer | Own data within the faculty | |
| Secretary | Faculty data | Yes |
| Admin | Operations summary | |

## Interfaces

- Uses `ICurrentUser` for the active assignment, `IFacultyDirectory` for scoped departments and `IAccountDirectory` for names on quota warnings.

## Business rules

- Dashboard statistics, warnings and report rows use the selected academic period and the active assignment's scope.

## Checks

- From the repository root, run `dotnet test --project backend/Tests/Fms.Api.Tests -- --filter-class '*.DashboardPermissionTests' --filter-class '*.ModuleBehaviorTests'` with `FMS_TEST_DB`.
