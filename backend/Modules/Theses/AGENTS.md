# Theses

## Purpose

Graduation theses, their four milestones and the defence councils (FR-3.3, UC-02). Only the tables exist so far. There is no API or screen yet.

## Data

- Owns: `theses`, `thesis_milestones`, `thesis_councils` and `thesis_council_members`.
- Reads: `users`, `departments`, `semesters`, `students` and `files`.

## Permissions

Not defined yet. They come with the approved brief of the module.

## Interfaces

- Offers: none.
- Uses: none.

## Business rules

- Each attempt is one row. A student has one thesis per semester and at most one that is not `FAILED`, so a retake needs the earlier attempt to be recorded as failed. Old attempts stay as they are.
- The database does not check that a retake is in a later semester. The change that registers a thesis must.
- The reviewer is not the supervisor (document 02, section 2.4).
- A thesis and its council are in the same semester. A council has at most one chair and one secretary.

## Checks

- `dotnet test --solution backend/Fms.slnx` with `FMS_TEST_DB` set
