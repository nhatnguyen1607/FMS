# Accounts

Accounts owns the public tables `users`, `assignments` and `audit_logs`. The audit table accepts inserts only. Google identity matching keeps existing user IDs. A session requires an active user and at least one assignment. Access follows the selected assignment.

- Admin manages assignments across the school and cannot revoke their own Admin assignment.
- Dean manages ViceDean, DepartmentHead, Lecturer and Secretary assignments in their faculty for users within scope, excluding administrators. A Dean cannot grant themselves an assignment.
- Local Development can opt in to seven sample accounts through `Auth:EnableSampleAccounts`.

Read foundation tables through SQL joins. Use the Faculties module to create the sample department.

Run `dotnet test --solution backend/Fms.slnx` with `FMS_TEST_DB` for the PostgreSQL checks.
