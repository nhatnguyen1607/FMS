# E-Office

## Purpose

Requests approved online: leave, travel, class changes, internship letters and purchases (FR-6.1).

## Data

- Owns: `requests`, `request_steps`, `class_changes` and `delegations`.
- Reads: `users`, `assignments`, `faculties`, `departments`, `semesters`, `students` and `files`.

## Permissions

| Role | Sees | May do |
| --- | --- | --- |
| Lecturer | Own requests | Write and submit own requests, withdraw before a decision |
| DepartmentHead | Own requests and submitted requests of the department | Write and submit own requests, withdraw before a decision, decide the department step |
| Dean | Submitted requests of the faculty | Decide the faculty step, grant and end delegations |
| ViceDean | Submitted requests of the faculty during a valid delegation | Decide the faculty step during that delegation |
| Secretary | Submitted requests and referral drafts of the faculty | Write referral letters, edit before a decision |
| Admin IT | Submitted requests of the whole school | Read |

`RequestScope` restricts reads. `RequestRules` drives both the actions in a detail and changes. A Dean cannot create requests in their faculty under another role. An author never decides their own request, and only reads it while working as Dean, Vice Dean or Admin IT.

## Interfaces

- Uses: `ILecturerTimetable` from Teaching, `IFileStore` from Files, and the shared current user, audit and notification interfaces.
- Implements: `IRecordNames` for requests and delegations, and `IRoleRevocation` to end delegations.

## Business rules

- Submission records the approver roles. Referral letters and requests from a department head in their own department go straight to the Dean. Other requests start at the department step.
- The current step becomes overdue after 48 hours. Delegation dates are inclusive and follow the date in Vietnam. A delegation ends when the Dean who gave it loses that role in the faculty.
- Changes to existing requests lock the row and compare the version. Class changes also lock by lecturer of the class and by session. A decision holds the delegation it relies on, so the Dean cannot end it halfway.
- An approved class change frees its original slot and takes the new one for every lecturer of the class. A class code is unique in a semester, so one session is moved once in the whole school. The new time must be free for every lecturer of the class, counting requests that still wait; the refusal never tells what such a request of somebody else says. The training office still owns and updates the timetable.
- History and messages are saved in the transaction that makes the change. The history of a draft only tells that it was written or edited, because Admin IT reads the history. What was sent is recorded on submission.

## Checks

- `dotnet test --solution backend/Fms.slnx` with `FMS_TEST_DB` set
