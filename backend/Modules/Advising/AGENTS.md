# Advising

## Purpose

Student classes with their advisers, results, academic warnings and the notes of the advisers (FR-5.1, FR-5.2). Only the tables exist so far.

## Data

- Owns: `class_advisers`, `course_results`, `student_semesters` and `advising_entries`.
- Reads: `users`, `semesters`, `courses`, `student_classes`, `students` and `files`.

## Permissions

Document 04 decides. They come with the API of the module.

## Interfaces

- Offers: none.
- Uses: none.

## Business rules

- The school sends the advisers, the results and the warnings. FMS only shows them and never works out a warning itself.

## Checks

- `dotnet test --solution backend/Fms.slnx` with `FMS_TEST_DB` set
