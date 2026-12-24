# Progress

Update this file in the same commit as the work it describes.

## Done

- Sign-in, permissions and the dashboard, built before this process existed.
- Foundation: handoff files, lint, tests, Git hooks, CI.
- Permission tests for every role, covering administration, the dashboard and reports.
- Shared roles, page frame and its styles moved to `frontend/src/shared`. Features no longer import each other.
- Schema changes run as numbered migrations with a checksum.
- Backend split into the Faculties, Accounts and Dashboard modules, each with its own schema.
- Screens redesigned after the interface specification: metric cards, status labels, tables.
- One standard for role names and sample accounts.

## Next

1. Add the default security layers and the activity history. Add screens for departments and semesters.
2. Build the lecturers module as the model for the others.
3. Build the remaining modules, then the dashboard, then connections to outside systems.

## Decisions

- One backend made of separate modules, each with its own schema and tests.
- Dashboard comes after the modules, outside systems come last.
- Database, backend and frontend start separately.

## Known gaps

- Shared page styles in `frontend/src/shared/workspace.css` still use the `dash-` prefix from the dashboard.
- A Department Head is linked to a department by its name, not its id. Renaming the department breaks the link.
- Academic years and semesters are plain numbers in the dashboard tables. There is no list of semesters yet.
- Permission changes and approvals leave no history.
- There is no deployment. It needs a target server, a domain and somewhere to keep secrets.
