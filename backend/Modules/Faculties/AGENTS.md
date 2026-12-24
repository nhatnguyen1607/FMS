# Faculties

## Purpose

Manage the faculty directory and provide ordered faculty and department lookups.

## Data

- Schema `fms_faculties` contains `faculties` and `departments`. Each department belongs to a faculty.

## Permissions

| Role | May read | May change |
| --- | --- | --- |
| SuperAdmin | All faculties through the Accounts overview | Create, rename and delete faculties |
| Dean | Own faculty through the Accounts overview | |

## Interfaces

- Offers `IFacultyDirectory` for ordered faculty and department reads and a faculty lock for assignment writes.
- Offers `IFacultyUsage` for other modules to register checks that run before deletion.
- Uses the signed-in user from `Fms.Shared`.

## Business rules

- Faculty names are unique without regard to case. Faculties referenced by departments or assignments cannot be deleted.

## Checks

- From the repository root, run `dotnet test --project backend/Tests/Fms.Api.Tests -- --filter-class '*.AdministrationPermissionTests' --filter-class '*.ModuleBehaviorTests'` with `FMS_TEST_DB`.
