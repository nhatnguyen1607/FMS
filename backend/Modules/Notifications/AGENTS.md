# Notifications

## Purpose

Messages to one person about one record. Only the tables exist so far. There is no API or screen yet.

## Data

- Owns: `notifications`.
- Reads: `users`.

## Permissions

Not defined yet. They come with the approved brief of the module.

## Interfaces

- Offers: none.
- Uses: none.

## Business rules

- `record_type` and `record_id` name the record, as in `audit_logs`.

## Checks

- `dotnet test --solution backend/Fms.slnx` with `FMS_TEST_DB` set
