# E-Office

## Purpose

Requests approved online: leave, travel, class changes, internship letters and purchases (FR-6.1).

## Data

- Owns: `requests`, `request_steps`, `class_changes` and `delegations`.
- Reads: `users`, `assignments`, `faculties`, `departments`, `semesters`, `students` and `files`.

## Permissions

| Role | Sees | May do |
| --- | --- | --- |
| Lecturer | Own requests | Write and submit own requests, withdraw before a decision, copy a closed one, ask to cancel an approved one |
| DepartmentHead | Own requests and submitted requests of the department | The same as a Lecturer, and decide the department step |
| Dean | Submitted requests of the faculty | Decide the faculty step, a department step that waits over 48 hours and cancellations, grant and end delegations |
| ViceDean | Own requests, and submitted requests of the faculty during a valid delegation | The same as a Lecturer, and decide like the Dean during that delegation |
| Secretary | Own requests, submitted requests and referral drafts of the faculty | Write referral letters and own requests except class changes, edit before a decision |

`RequestScope` restricts reads. Admin only manages the system and gets 403. `RequestRules` drives both the actions in a detail and changes. A Dean cannot create requests in their faculty under another role. An author never decides their own request, and only reads it while working as Dean.

## Interfaces

- Uses: `ILecturerTimetable` from Teaching, `IFileStore` from Files, and the shared current user, audit and notification interfaces.
- Offers: `IClassDay`, the timetable for a date after approved class moves, and the day lock shared with Labs.
- Uses room bookings through `IRoomBookings`, implemented by Labs.
- Offers the view `acting_deans`, which `Change.DeansOfFaculty` reads for messages to the Dean.
- Implements: `IDelegatedRoles` for a Vice Dean who acts as the Dean, `IRecordNames` for requests and delegations, `IRoleRevocation` to end delegations, and `ILateHistory` to record delegations that ran out, once, before the history is read.

## Business rules

- An edit while waiting notifies the author and current step recipients including delegates, once each except the editor.

- With `overdue=true`, sort by the time the current step started, oldest first, within the existing scope.

- A referral letter is for an internship, so students who were expelled or have graduated get no new one and none is submitted or edited for them. FMS chose this; the school has not described it. Letters already sent stay readable and can be decided.
- Submission records the approver roles. Referral letters and requests from a department head in their own department go straight to the Dean. Requests of a Vice Dean and a Secretary have no department and also go straight to the Dean. Other requests start at the department step.
- When the department step is overdue, the Dean or the delegated Vice Dean may decide it too (`in_place`). Their approval counts for both steps, and the department head is told.
- An approved request holds until the faculty confirms the cancellation that the author asked for, then it is `CANCELLED`. Not once its days have passed. A cancelled class change needs the old time to be free again.
- `AbsenceReader` tells the author and the approver about a leave or travel request: days in the past, other requests for these days and the classes they teach. It only warns. FMS chose these four rules; the school has not described them.
- A delegation covers requests only or everything (`covers`). With everything, the Vice Dean gets the role of the Dean until its last day, in every module. `Assignment.IsDeanInPerson` keeps granting delegations and closing a year with the Dean.
- The current step becomes overdue after 48 hours. Delegation dates are inclusive and follow the date in Vietnam. A delegation ends when the Dean who gave it loses that role in the faculty.
- Changes to existing requests lock the row and compare the version. Class changes also lock by new day and by session. A decision holds the delegation it relies on, so the Dean cannot end it halfway.
- An approved class change frees its original slot and takes the new one. A class code is unique in a semester, so one session is moved once in the whole school.
- `ClassChangeClashes` compares the new time with the whole school: the class itself, every lecturer of it and the room, against the timetable of the training office and approved changes. A clash refuses the request when it is written, when it is sent and at every approval. Requests that still wait only give a warning, which names neither the author nor the request. Changes and Lab bookings onto the same day wait for each other. An approved Lab booking also refuses a room clash. A waiting booking or a booking by a lecturer of the class gives a warning.
- Not compared, because FMS holds no data for it: which students attend a class, and the clock time of a period (so the hours of a thesis council cannot be compared).
- History and messages are saved in the transaction that makes the change. The history of a draft only tells that it was written or edited, because Admin IT reads the history. What was sent is recorded on submission.

## Checks

- `dotnet test --solution backend/Fms.slnx` with `FMS_TEST_DB` set
