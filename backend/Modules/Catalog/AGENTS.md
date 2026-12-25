# Catalog

## Purpose

Training lists that several modules share: semesters, majors, courses and students. Only the tables exist so far. There is no API or screen yet.

## Data

- Owns: `semesters`, `majors`, `courses` and `students`. Any module may point foreign keys at them and read them with a JOIN.
- Reads: `faculties` and `departments`.

## Permissions

Not defined yet. They come with the approved brief of the module.

## Interfaces

- Offers: none.
- Uses: none.

## Business rules

- A semester code is the first year of the academic year and the semester number, such as `20261` for semester 1 of 2026-2027 (document 02, section 2.2). `academic_year` holds that first year.
- A course without a major has no expertise to compare with. Show that it is missing.

## Checks

- `dotnet test --solution backend/Fms.slnx` with `FMS_TEST_DB` set
