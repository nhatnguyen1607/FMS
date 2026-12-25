# Lecturers

## Purpose

Lecturer profiles: academic rank and degree, which the school sends, and the CV part that is written in FMS: research interests and qualifications. Approved majors, faculty rules and yearly workloads have tables but no API or screen yet.

## Data

- Owns: `lecturer_profiles` (one optional row per person; no row means nothing is filled in) and `lecturer_qualifications`. Also `lecturer_majors`, `faculty_rules` (coefficients, quotas and limits) and `lecturer_workloads`.
- Reads: `users`, `assignments`, `faculties`, `departments` and `majors` through SQL joins. It never writes them and never copies a name, email, staff code, faculty or department.

## Permissions

A lecturer is a person with at least one of the roles Dean, ViceDean, DepartmentHead and Lecturer. Rights follow the active assignment.

| Role | May read | May change the CV part |
| --- | --- | --- |
| Admin | Whole school | Whole school |
| Secretary | Own faculty | Own faculty |
| Dean, ViceDean | Own faculty | Own profile |
| DepartmentHead | Own department | Own profile |
| Lecturer | Own profile, no list | Own profile |

Lecturers can always read and change their own profile, whatever the active role. Nobody changes rank and degree in FMS.

## Interfaces

- Offers: `ITeachingStandards`, which reads approved coefficients, teaching quotas and approved majors. `IFacultyLimits`, which reads approved limits.
- Uses: `ICurrentUser` and `IAuditLog` from `Fms.Shared`.

## Business rules

- `LecturerScope.For` decides who may look at other people. `LecturerDirectory.FindAccessAsync` decides everything about one profile; call it before every read or change.
- Every query uses `VisibleRoles`, so roles and departments of other faculties are never shown, not even through a filter. Only the owner of a profile sees all of their own roles.
- Outside the scope and not a lecturer give the same 404.
- `TitleReceiver` replaces rank and degree with what the school sent, also with an empty value. It never touches the CV part.
- Every change starts with `BeginChangeAsync`, which locks the profile, and writes its history row in the same transaction. A change that changes nothing writes no row.
- A rule that is missing or not approved is shown as not configured, never as 0.
- The hours in `lecturer_workloads` are written together when the Dean closes the year. Before that they are calculated from the other modules.

## Checks

- `dotnet test --solution backend/Fms.slnx` with `FMS_TEST_DB` set
