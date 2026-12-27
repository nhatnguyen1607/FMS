# Accounts

Accounts owns the public tables `users`, `assignments` and `audit_logs`. The audit table accepts inserts only. Google identity matching keeps existing user IDs. A session requires an active user and at least one assignment. Access follows the selected assignment. A browser tab names its own in the `X-FMS-Assignment` header (a file link in `?assignment=`), so two tabs can work in two roles; only an assignment of the signed-in person counts. A session ends after one hour without a request. Outside authentication, writes with a valid but stale assignment header return 409. Reads still fall back to the first role. Active delegations count as assignments.

- Only an Admin grants and revokes assignments, for every role and the whole school. An Admin also blocks and unblocks people, and cannot block themselves, grant to themselves or revoke their own Admin assignment.
- A Vice Dean has one portfolio: training, research or facilities. The facilities portfolio approves laboratory bookings (document 04).
- A Dean only reads the people of their faculty, excluding administrators.
- `PeopleReceiver` saves the staff code, email, name and department that the school sent. New people get no role. Roles, status and people who are no longer sent stay. An email that belongs to another staff code is refused.
- `users.last_received_at` is the last delivery that named the person. `AccountSql.NoLongerReceived` finds who has rights but is missing from the newest one. FMS only shows them; an Admin decides, because the file may be incomplete.
- `AccessStore.GrantLecturersAsync` gives the Lecturer role to everybody whom `AccountSql.WaitsForLecturerRole` finds: active, in the newest delivery, without any role. It leaves out people who once had a role revoked, so an Admin decides about them one by one.
- `DeliveryLog` keeps what came of every load of the data of the offices in `audit_logs` (`school_data`). `Fms.Api` does the loading through `ISchoolDataReceiver`.
- For a Lecturer, the department in a grant is where the person works and is stored in `users.department_id`. For a DepartmentHead it fills that column only when it is empty. The next data of the school replaces it.
- Admin changes that grant or revoke assignments or change account status take the lock in `AccessStore.IsStillAdminAsync`, which then checks the caller again. Any new change that can take rights from an Admin must do the same, so the school always keeps an active Admin.
- `Auth:FirstAdminEmail` gives Admin to one person at startup while nobody has it, and unblocks them. Never print or log the value.
- Local Development can opt in to seven sample accounts through `Auth:EnableSampleAccounts`.

`AuditLog` implements `IAuditLog` from `Fms.Shared`. Every change writes its history row in the same transaction, with only the business fields that matter. Never record a Google id, token or cookie. Sample accounts write no history.

`UserFilter` checks the query parameters of `GET /users` and `UserDirectory` applies them. A Dean's filters must only match assignments and departments of the Dean's faculty.

Revoking a role calls every `IRoleRevocation` in the same transaction, so a module can end what depended on that role.

A module can lend a role for some days through `IDelegatedRoles`. The session then offers it beside the person's own assignments, and `Assignment.ActingUntil` holds its last day.

Read foundation tables through SQL joins. Use the Faculties module to create the sample department.

`GoogleSignIn` decides who may enter and records every sign-in, sign-out, refusal and its reason, except for sample accounts. An answer of Google without an identity (cancelled or invalid) is not recorded, because anybody could fill the history with it. Downloads, exports and sign-ins are recorded through `AccessHistory` in `Fms.Shared`; opening a page is not. Without a type filter the history leaves out sign-ins and downloads; the type `all` shows them.

Admin can page and filter audit history, and search it by person or by the name or code of a record. The reader uses Vietnam calendar dates. It tells who did what to which record. It shows the values only for the types in `AuditItem.ShownValueTypes`, which an Admin works with, because an Admin does not read the content of the faculties' work. A new type is hidden until it is added there. Downloads show the record type and, when a file id was recorded, the PDF size. Never resolve the parent name or expose uploaded names. Only parents in `ShownValueTypes` can match a download by name. Accounts implements `IRecordNames` for users and assignments.

Run `dotnet test --solution backend/Fms.slnx` with `FMS_TEST_DB` for the PostgreSQL checks.
