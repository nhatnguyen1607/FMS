# Files

## Purpose

Records of uploaded files. The content itself is not in the database. Only the tables exist so far. There is no API or screen yet.

## Data

- Owns: `files`. Any module may point foreign keys at it.
- Reads: `users`.

## Permissions

Not defined yet. They come with the approved brief of the module.

## Interfaces

- Offers: none.
- Uses: none.

## Business rules

- A file row never changes. A new upload is a new row.

## Checks

- `dotnet test --solution backend/Fms.slnx` with `FMS_TEST_DB` set
