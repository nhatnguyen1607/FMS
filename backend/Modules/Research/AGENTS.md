# Research

## Purpose

Research outputs and how their hours are shared between authors (FR-4.1, UC-03). Only the tables exist so far. There is no API or screen yet.

## Data

- Owns: `research_outputs` and `research_authors`.
- Reads: `users` and `files`.

## Permissions

Not defined yet. They come with the approved brief of the module.

## Interfaces

- Offers: none.
- Uses: none.

## Business rules

- The status is `PENDING`, `VERIFIED` or `REJECTED` (document 02, section 2.3). The secretary verifies first; the approval of the vice dean is `approved_at` on a verified row.
- A rejection needs a reason.
- The same DOI, or the same title and category, appears once in an academic year (UC-03 E1). Co-authors join the existing output.
- `converted_hours` stays empty until the school provides the rules.

## Checks

- `dotnet test --solution backend/Fms.slnx` with `FMS_TEST_DB` set
