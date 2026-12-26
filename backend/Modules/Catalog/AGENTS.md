# Catalog

## Purpose

Training lists that several modules share: semesters, majors, courses, student classes, students and curricula (FR-3.1). The training office owns them, so the API only reads semesters, courses and programmes. Theses offers students for registration. Advising lists classes and students for the active role.

## Data

- Owns: `semesters`, `majors`, `courses`, `student_classes`, `students`, `programs`, `program_courses` and `program_outcomes`. Any module may point foreign keys at them and read them with a JOIN.
- Reads: `faculties` and `departments`.

## Permissions

Everyone who signed in may read the semesters. Nobody writes any of these tables in FMS.

| Role | Reads courses | Reads programmes |
| --- | --- | --- |
| Admin | Whole school | Whole school |
| Dean, ViceDean for training, Secretary | Own faculty | Own faculty |
| DepartmentHead | Own department | Own faculty |
| ViceDean for research, Lecturer | No | No |

## Interfaces

- Implements `IRecordNames` for semesters, majors, courses, students, student classes and programmes.
- Uses: `ICurrentUser` and `IAuditLog` from `Fms.Shared`.

## Business rules

- A semester code is the first year of the academic year and the semester number, such as `20261` for semester 1 of 2026-2027 (document 02, section 2.2). `academic_year` holds that first year.
- `CatalogReceiver` adds semesters, courses and students that the school sent and updates changed ones, found by their code. Rows that are no longer sent stay, because plans point at them.
- The dates come from the yearly plans of the school, one per cohort. A semester starts with the earliest cohort and ends with the last exam week of the latest one, so two semesters may overlap.
- A programme belongs to one major and applies from `first_cohort` until the major gets a newer one. A major never changes its faculty and a programme never its major.
- `CurriculumReceiver` takes the courses and the outcomes (PLO) of every programme in the file as the complete list. A programme that is not in the file keeps its list.
- An outcome that changed or was taken back is never edited or deleted, because the matrix of an approved syllabus points at it. The old row gets `retired_at`, a changed text becomes a new row, and an outcome that returns with the same text is current again.
- `courses.csv` has no major, so a received course has none. A course without a major has no expertise to compare with. Show that it is missing.
- After students, Catalog receives study status, decision date and semester from `student_statuses.csv`. Keep omitted statuses. A new decision may return a student to studying. Record the previous and new values only on change.
- `StudentClassReceiver` receives student classes and their members for Advising. The class and its students share one faculty. A class with members cannot change faculty.

## Checks

- `dotnet test --solution backend/Fms.slnx` with `FMS_TEST_DB` set
