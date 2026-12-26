# E-Office

## Purpose

Requests that are approved online: leave, travel, class changes, internship letters and purchases (FR-6.1). Only the tables exist so far.

## Data

- Owns: `requests`, `request_steps`, `class_changes` and `delegations`.
- Reads: `users`, `faculties`, `departments`, `semesters`, `students` and `files`.

## Permissions

Document 04 decides. They come with the API of the module.

## Interfaces

- Offers: none.
- Uses: none.

## Business rules

- The 48 hours of FR-1.2 count from `request_steps.received_at`.

## Checks

- `dotnet test --solution backend/Fms.slnx` with `FMS_TEST_DB` set
