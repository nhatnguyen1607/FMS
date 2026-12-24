# Progress

Update this file in the same commit as the work it describes.

## Done

- Working base: handoff files, lint, tests, Git hooks, CI, numbered migrations with a checksum.
- Foundation database: `users`, `faculties`, `departments`, `assignments`, `audit_logs`, joined by foreign keys.
- Google sign-in only. The first sign-in records a person without rights. Passwords, the account form and Super Admin are gone.
- Administration screen with filters by faculty, department and role, and a profile page for other roles.
- The first dashboard was removed. It is still in the Git history.

## Next

Stop after each step so the result can be reviewed.

1. Backend: write the activity history, manage departments, block people, set up the first Admin IT, filter and page on the server.
2. Screens for the same functions.
3. Lecturers module. Write its design before any code.
4. The remaining modules one at a time, then the dashboard, then connections to outside systems.

## Decisions

- One backend made of separate modules, one database, one schema, foundation tables shared by foreign key.
- A table is added only when a document asks for it and its module is being built.
- Database, backend and frontend start separately.

## Known gaps

- `audit_logs` exists and cannot be changed, but nothing writes to it yet.
- Departments can only be added in the database until step 1.
- A new database has no Admin IT until step 1, except the sample account on a developer's computer.
- There is no deployment. It needs a target server, a domain and somewhere to keep secrets.
- Google sign-in needs a client ID, a secret and the allowed email domain from the school.
