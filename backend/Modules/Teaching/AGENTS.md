# Teaching

## Purpose

Teaching plans: which lecturer teaches which class (FR-3.2, UC-01). Only the tables exist so far. There is no API or screen yet.

## Data

- Owns: `teaching_plans` (one per department and semester), `course_sections`, `section_sessions` and `teaching_assignments`.
- Reads: `users`, `departments`, `semesters` and `courses`.

## Permissions

Not defined yet. They come with the approved brief of the module.

## Interfaces

- Offers: none.
- Uses: none.

## Business rules

- A plan is submitted and reviewed as a whole. Its status goes `DRAFT`, `DEPT_PROPOSED`, `DEAN_APPROVED`, `SYNCED_SIS` (document 02, section 2.2) or `REJECTED` (document 04, UC-01 E3).
- A rejection needs a reason. So does a Dean who reopens an approved plan, which returns to `DRAFT`.
- A section has at most one `MAIN` lecturer.
- The database does not check timetable clashes, because they span plans of several departments. The change that assigns a lecturer must lock that lecturer and check.
- `k_size`, `k_lang` and `converted_hours` stay empty until the school provides them.

## Checks

- `dotnet test --solution backend/Fms.slnx` with `FMS_TEST_DB` set
