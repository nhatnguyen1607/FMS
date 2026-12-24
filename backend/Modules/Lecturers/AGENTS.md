# Lecturers

## Purpose

Lecturer profiles: academic rank, degree, research interests and qualifications. Quotas, coefficients and majors do not belong here; they come with a later module.

## Data

- Owns: `lecturer_profiles` (one optional row per person; no row means nothing is filled in) and `lecturer_qualifications`.
- Reads: `users`, `assignments`, `faculties` and `departments` through SQL joins. It never writes them and never copies a name, email, staff code, faculty or department.

## Permissions

A lecturer is a person with at least one of the roles Dean, ViceDean, DepartmentHead and Lecturer. Rights follow the active assignment.

| Role | May read | May change |
| --- | --- | --- |
| Admin | Whole school | Whole school |
| Secretary | Own faculty | Own faculty |
| Dean, ViceDean | Own faculty | Own profile, without titles |
| DepartmentHead | Own department | Own profile, without titles |
| Lecturer | Own profile, no list | Own profile, without titles |

Lecturers can always read and change their own profile, whatever the active role. Titles need Admin or Secretary with the person in scope.

## Interfaces

- Offers: none.
- Uses: `ICurrentUser` and `IAuditLog` from `Fms.Shared`.

## Business rules

- `LecturerScope.For` decides who may look at other people. `LecturerDirectory.FindAccessAsync` decides everything about one profile; call it before every read or change.
- Every query uses `VisibleRoles`, so roles and departments of other faculties are never shown, not even through a filter. Only the owner of a profile sees all of their own roles.
- Outside the scope and not a lecturer give the same 404.
- Every change starts with `BeginChangeAsync`, which locks the profile, and writes its history row in the same transaction. A change that changes nothing writes no row.

## Checks

- `dotnet test --solution backend/Fms.slnx` with `FMS_TEST_DB` set
