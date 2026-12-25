# Catalog

## Purpose

Training lists that several modules share: semesters, majors, courses and students. Semesters can be read and courses can be managed. Majors and students only have tables.

## Data

- Owns: `semesters`, `majors`, `courses` and `students`. Any module may point foreign keys at them and read them with a JOIN.
- Reads: `faculties` and `departments`.

## Permissions

Everyone who signed in may read the semesters. Nobody can write them.

| Role | Reads courses | Adds, changes, deletes courses |
| --- | --- | --- |
| Admin | Whole school | No |
| Dean, ViceDean for training | Own faculty | No |
| ViceDean for research, Lecturer | No | No |
| DepartmentHead | Own department | No |
| Secretary | Own faculty | Own faculty |

## Interfaces

- Offers: `ISemesterSource`, which says where the semesters of the school come from.
- Uses: `ICurrentUser` and `IAuditLog` from `Fms.Shared`.

## Business rules

- A semester code is the first year of the academic year and the semester number, such as `20261` for semester 1 of 2026-2027 (document 02, section 2.2). `academic_year` holds that first year.
- FMS never creates a semester. At every start it receives the list from `ISemesterSource`, adds new ones and corrects changed dates. `ConfiguredSemesters` reads `backend/Fms.Api/semesters.json` until the API of the school is connected; then only that class is replaced.
- The dates come from the yearly plans of the school, one per cohort. A semester starts with the earliest cohort and ends with the last exam week of the latest one, so two semesters may overlap.
- A course stays in the department it was added to. A course that a section uses cannot be deleted.
- A course without a major has no expertise to compare with. Show that it is missing.

## Checks

- `dotnet test --solution backend/Fms.slnx` with `FMS_TEST_DB` set
