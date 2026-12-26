# Laboratories

## Purpose

Bookings of laboratories, their equipment and damage reports (FR-6.2). Only the tables exist so far.

## Data

- Owns: `lab_rooms`, `lab_equipment`, `lab_bookings` and `equipment_reports`.
- Reads: `users`, `faculties` and `departments`.

## Permissions

Document 04 decides. They come with the API of the module.

## Interfaces

- Offers: none.
- Uses: none.

## Business rules

- The database refuses two approved bookings of one room that share a period. Waiting bookings may overlap.

## Checks

- `dotnet test --solution backend/Fms.slnx` with `FMS_TEST_DB` set
