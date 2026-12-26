# Notifications

## Purpose

Messages to one person about one record. Other modules can send them. The API lists messages and counts unread messages.

## Data

- Owns: `notifications`.
- Reads: `users`.

## Permissions

Any signed-in person can read and mark their own messages as read. Writes require the app header. Kinds listed by an `INotificationRights` are listed, counted and marked only while the person may read about that record. Others stay in the table unread. Marking a message twice keeps its first read time and writes no history.

## Interfaces

- Offers: `INotificationSender`, declared in `Fms.Shared`. It writes inside the transaction of the caller, so a message is only kept when the change is.
- Uses: `ICurrentUser`, `INotificationRights` of the module that sends a sensitive kind, and the shared record-name lookup.

## Business rules

- `record_type` and `record_id` name the record, as in `audit_logs`.

## Checks

- `dotnet test --solution backend/Fms.slnx` with `FMS_TEST_DB` set
