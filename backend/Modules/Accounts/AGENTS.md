# Accounts

## Purpose

Sign in users, resolve their active assignments and administer accounts and assignments.

## Data

- Schema `fms_access` contains `users`, `assignments` and the original seed marker in `schema_versions`.

## Permissions

| Role | May read | May change |
| --- | --- | --- |
| Signed-in users | Own session | Select one of their assignments and sign out |
| SuperAdmin | All accounts, assignments and faculties in the overview | Create accounts and grant or revoke assignments |
| Dean | Non-super-admin accounts and assignments in their active faculty | Grant and revoke delegated roles in their active faculty and create accounts with those roles |

## Interfaces

- Offers `IAccountDirectory` for account names by ID and supplies `ICurrentUser` for authenticated requests.
- Uses `IFacultyDirectory` for faculty lookups and assignment writes. Implements `IFacultyUsage` for assignment references.

## Business rules

- Delegated roles are ViceDean, DepartmentHead, Lecturer and Secretary. A Dean cannot grant an assignment to themselves.
- An assignment needs an existing faculty. Sign-in uses the first eligible assignment in database faculty and role order for non-super-admins.

## Checks

- From the repository root, run `dotnet test --project backend/Tests/Fms.Api.Tests -- --filter-class '*.AuthenticationWithoutDatabaseTests' --filter-class '*.AdministrationPermissionTests' --filter-class '*.PermissionTests' --filter-class '*.ModuleBehaviorTests'` with `FMS_TEST_DB` for PostgreSQL cases.
