# Lecturers

## Purpose

Lecturer profiles: academic rank and degree, which the school sends, and the CV part that is written in FMS: research interests and qualifications. Also the numbers a faculty decides for a year, and the yearly hours of its lecturers. Approved majors have a table but no API or screen yet.

## Data

- Owns: `lecturer_profiles` (one optional row per person; no row means nothing is filled in) and `lecturer_qualifications`. Also `lecturer_majors`, `faculty_rules` (coefficients, quotas and limits) and `lecturer_workloads`.
- Reads: `users`, `assignments`, `faculties`, `departments` and `majors` through SQL joins. It never writes them and never copies a name, email, staff code, faculty or department.

## Permissions

A lecturer is a person with at least one of the roles Dean, ViceDean, DepartmentHead and Lecturer. Rights follow the active assignment. Admin only manages the system and gets 403.

| Role | May read | May change the CV part |
| --- | --- | --- |
| Secretary | Own faculty | Own faculty |
| Dean, ViceDean | Own faculty | Own profile |
| DepartmentHead | Own department | Own profile |
| Lecturer | Own profile, no list | Own profile |

Lecturers can always read and change their own profile, whatever the active role. Nobody changes rank and degree in FMS.

| Role | Faculty rules (`RuleScope`) | Yearly hours (`WorkloadScope`) |
| --- | --- | --- |
| Secretary | Read and enter, own faculty | Nothing |
| Dean | Read and approve, own faculty | Own faculty with quotas, closes the year |
| ViceDean, Lecturer | Read, own faculty | Own hours |
| DepartmentHead | Read, own faculty | Own hours, and missing teaching hours in the own department |

Quotas are only for the person and the Dean (NFR-SEC-01).

## Interfaces

- Offers: `ITeachingStandards`, which reads approved coefficients, teaching quotas and approved majors. `IFacultyLimits`, which reads approved limits. `RuleCodes`, the codes of all numbers. `IClosedYears`, which every module asks before it changes something that counts for hours. `HomeFaculty`, the faculty of a person.
- Asks from other modules: `IWorkloadSource` brings hours and open work, `IRuleFollower` updates what depends on a number. Teaching, Theses and Research implement them.
- Uses: `ICurrentUser` and `IAuditLog` from `Fms.Shared`.

## Business rules

- Only the Dean may filter by `overloaded=true` or see faculty and department rates. Sum known hours and reduced quotas before dividing. Unknown values are counted separately for teaching and research. The indexed paper target is a whole limit from 1 to 10000 and cannot qualify a year for closing.

- `LecturerScope.For` decides who may look at other people. `LecturerDirectory.FindAccessAsync` decides everything about one profile; call it before every read or change.
- Every query uses `VisibleRoles`, so roles and departments of other faculties are never shown, not even through a filter. Only the owner of a profile sees all of their own roles.
- Outside the scope and not a lecturer give the same 404.
- `TitleReceiver` replaces rank and degree with what the school sent, also with an empty value. It never touches the CV part.
- Every change starts with `BeginChangeAsync`, which locks the profile, and writes its history row in the same transaction. A change that changes nothing writes no row.
- A rule that is missing or not approved is shown as not configured, never as 0.
- A changed number loses its approval. The thesis weights lose it together, and so do the size tiers. Only approved numbers are used.
- `RuleCatalogue` lists Vietnamese names and bounds for validation messages. Class size and both language coefficients start at 0.01 to match the positive teaching columns. FMS never proposes a value.
- Quotas and reductions come from the personnel office through `QuotaReceiver`. FMS has no way to change them. A file never changes a closed year.
- Hours above the quota = teaching + theses - (teaching quota - reduction). Research is compared with its own quota and never makes up for teaching.
- The hours in `lecturer_workloads` are written together when the Dean closes the year in person, not somebody who acts for them. Before that they are calculated from the other modules.
- A year can be closed when semesters 1 and 2 were received, it is over, at least one coefficient is approved, no number is missing and no work is open. It cannot be opened again.
- Lock order: `IClosedYears.IsClosedAsync` takes a shared lock for the year. Call it before locking rows that an `IRuleFollower` writes. Saving and approving numbers and closing take the exclusive lock.

## History and exports

Deans and Secretaries can export the lecturer list for their faculty. Only Deans can export faculty yearly hours. Lecturers implements `IRecordNames` for profiles, qualifications, faculty rules and yearly workloads.

## Checks

- `dotnet test --solution backend/Fms.slnx` with `FMS_TEST_DB` set
