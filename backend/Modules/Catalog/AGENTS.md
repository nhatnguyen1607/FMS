# Catalog

## Purpose

Training lists that several modules share: semesters, majors, courses and students. The training office owns them, so the API only reads semesters and courses. Students have no API of their own: the thesis module offers them when a topic is registered. Majors only have a table.

## Data

- Owns: `semesters`, `majors`, `courses` and `students`. Any module may point foreign keys at them and read them with a JOIN.
- Reads: `faculties` and `departments`.

## Permissions

Everyone who signed in may read the semesters. Nobody writes semesters, courses or students in FMS.

| Role | Reads courses |
| --- | --- |
| Admin | Whole school |
| Dean, ViceDean for training, Secretary | Own faculty |
| DepartmentHead | Own department |
| ViceDean for research, Lecturer | No |

## Interfaces

- Offers: none.
- Uses: `ICurrentUser` and `IAuditLog` from `Fms.Shared`.

## Business rules

- A semester code is the first year of the academic year and the semester number, such as `20261` for semester 1 of 2026-2027 (document 02, section 2.2). `academic_year` holds that first year.
- `CatalogReceiver` adds semesters, courses and students that the school sent and updates changed ones, found by their code. Rows that are no longer sent stay, because plans point at them.
- The dates come from the yearly plans of the school, one per cohort. A semester starts with the earliest cohort and ends with the last exam week of the latest one, so two semesters may overlap.
- The files have no majors yet, so a received course has none. A course without a major has no expertise to compare with. Show that it is missing.

## Checks

- `dotnet test --solution backend/Fms.slnx` with `FMS_TEST_DB` set
