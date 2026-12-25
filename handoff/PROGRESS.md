# Progress

Update this file in the same commit as the work it describes.

## Done

- Working base: handoff files, lint, tests, Git hooks, CI, numbered migrations with a checksum.
- Foundation database: `users`, `faculties`, `departments`, `assignments`, `audit_logs`, joined by foreign keys.
- Google sign-in only. The first sign-in records a person without rights. Passwords, the account form and Super Admin are gone.
- Administration screens: faculties, departments, and people with filters and paging on the server. Granting and revoking roles, blocking and unblocking. A profile page for every role.
- Every change to faculties, departments, roles and people writes one row to `audit_logs` in the same transaction.
- `Auth:FirstAdminEmail` gives a new database its first Admin IT.
- Lecturers module: a list with filters by faculty, department, academic rank and degree, and a profile with research interests, education and certificates. Every change is recorded in the history.
- Tables of the teaching, thesis, research and workload modules, with constraint tests. They have no API or screen yet.
- The first dashboard was removed. It is still in the Git history.

## Next

Stop after each step so the result can be reviewed.

1. Teaching assignment, theses, research, then quotas and yearly hours. Each starts with a short approved brief of its screens and permissions.
2. The dashboard, then connections to outside systems.

## Decisions

- One backend made of separate modules, one database, one schema, foundation tables shared by foreign key.
- A table is added only when a document asks for it and its module is being built. The 19 tables of the current phase were approved and created together.
- A student who takes a thesis again in a later semester failed the earlier one. Every attempt is kept.
- A department head sees the missing hours of lecturers in their own department. A Dean may reopen an approved teaching plan with a reason.
- Database, backend and frontend start separately.
- Until the personnel system is connected, the faculty secretary or Admin IT enters academic rank and degree.

## Known gaps

- Teaching quotas come with the teaching assignment module. The lecturer list has no Excel export yet.
- Leaving a profile while a form is open drops the text without a warning.
- The history has no screen yet; it can only be read in the database.
- Behind a proxy the history stores the proxy's address until deployment configures forwarded headers.
- There is no deployment. It needs a target server, a domain and somewhere to keep secrets.
- Google sign-in needs a client ID, a secret and the allowed email domain from the school.
