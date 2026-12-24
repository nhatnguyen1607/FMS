# Accounts

Accounts owns the public tables `users`, `assignments` and `audit_logs`. The audit table accepts inserts only. Google identity matching keeps existing user IDs. A session requires an active user and at least one assignment. Access follows the selected assignment.

- Admin manages assignments across the school, blocks and unblocks people, and cannot block themselves or revoke their own Admin assignment.
- Dean manages ViceDean, DepartmentHead, Lecturer and Secretary assignments in their faculty for users within scope, excluding administrators. A Dean cannot grant themselves an assignment.
- For a Lecturer, the department in a grant is where the person works and is stored in `users.department_id`. For a DepartmentHead it fills that column only when it is empty. Only an Admin moves a person who works in another faculty.
- Admin changes that block a person or revoke an assignment take the lock in `AccessStore.IsStillAdminAsync`, which then checks the caller again. Any new change that can take rights from an Admin must do the same, so the school always keeps an active Admin.
- `Auth:FirstAdminEmail` gives Admin to one person at startup while nobody has it, and unblocks them. Never print or log the value.
- Local Development can opt in to seven sample accounts through `Auth:EnableSampleAccounts`.

`AuditLog` implements `IAuditLog` from `Fms.Shared`. Every change writes its history row in the same transaction, with only the business fields that matter. Never record a Google id, token or cookie. Sample accounts write no history.

`UserFilter` checks the query parameters of `GET /users` and `UserDirectory` applies them. A Dean's filters must only match assignments and departments of the Dean's faculty.

Read foundation tables through SQL joins. Use the Faculties module to create the sample department.

Run `dotnet test --solution backend/Fms.slnx` with `FMS_TEST_DB` for the PostgreSQL checks.
