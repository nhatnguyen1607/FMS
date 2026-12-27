# Laboratories

## Purpose

Bookings of laboratories, their equipment and damage reports (FR-6.2).

## Data

- Owns: `lab_rooms`, `lab_equipment`, `lab_bookings` and `equipment_reports`.
- Reads: `users`, `assignments`, `faculties`, `departments` and the timetable through `IClassDay`.

## Permissions

| Active role | Bookings | Reports |
| --- | --- | --- |
| Lecturer | Reads own bookings, books with the department sent by the school | Reads own reports, reports equipment |
| DepartmentHead | Reads own and department bookings, books for the department | Reads own reports, reports equipment |
| Secretary | Reads faculty bookings, books, edits, cancels and decides | Reads faculty reports, reports and handles equipment |
| ViceDean for facilities | Reads and decides faculty bookings | Reads faculty reports and reports equipment |
| Dean | Faculty read access | Reads faculty reports and reports equipment |
| Admin IT | Nothing | Nothing |

These roles read their faculty's rooms, equipment and schedule. Admin IT keeps the rooms and their equipment throughout the school, without the purpose of a booking. A Vice Dean in another portfolio receives 403. An approver cannot decide their own booking. Room schedules show the purpose of an approved booking only to people who can read that booking.

## Interfaces

- Uses `IClassDay` from E-Office and shared audit, notifications, and current user interfaces.
- Implements `IRoomBookings` for E-Office and `IRecordNames` for rooms, equipment, bookings and reports.

## Business rules

- Reducing capacity must leave enough seats for every pending or approved booking from today onward. Report the number affected and the largest group.

- Waiting bookings sort by creation time. Report filter `OPEN` groups new and in-progress reports, oldest first.

- Room codes ignore case and spaces. Equipment codes ignore case. A room keeps its code and faculty. A room with equipment or bookings cannot be deleted.
- Booking changes use version checks and lock rows. Creation, editing and approval hold the room and day locks before checking clashes. Approved classes and bookings refuse the change. Waiting records only warn and do not name people. The exclusion constraint is the final guard for approved bookings.
- Stopping a room locks the same room row and refuses when today's or a future booking is pending or approved.
- Reports can be made for stopped rooms. Starting and finishing a report update the equipment condition in the same transaction. Equipment with a report cannot be deleted.
- A room counts equipment as broken when its condition says so or while a report about it is not done.
- History entries and messages are saved in the same transaction as the change. The actor receives no message.

## Checks

- `dotnet test --solution backend/Fms.slnx` with `FMS_TEST_DB` set
