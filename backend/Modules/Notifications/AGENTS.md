# Notifications

## Purpose

Messages to one person about one record. Other modules can send them. There is no API or screen to read them yet.

## Data

- Owns: `notifications`.
- Reads: `users`.

## Permissions

Not defined yet. They come with the approved brief of the module.

## Interfaces

- Offers: `INotificationSender`, declared in `Fms.Shared`. It writes inside the transaction of the caller, so a message is only kept when the change is.
- Uses: none.

## Business rules

- `record_type` and `record_id` name the record, as in `audit_logs`.

## Checks

- `dotnet test --solution backend/Fms.slnx` with `FMS_TEST_DB` set
