# Progress

Update this file in the same commit as the work it describes.

## Done

- Sign-in, permissions and the dashboard, built before this process existed.
- Foundation: handoff files, lint, tests, Git hooks, CI.
- Permission tests for every role, covering administration, the dashboard and reports.
- Shared roles, page frame and its styles moved to `frontend/src/shared`. Features no longer import each other.

## Next

1. Replace table creation at startup with migrations, then split the backend into modules. Apply the colours of the interface specification.
2. Add the default security layers and the activity history.
3. Build the lecturers module as the model for the others.
4. Build the remaining modules, then the dashboard, then connections to outside systems.

## Decisions

- One backend made of separate modules, each with its own schema and tests.
- Dashboard comes after the modules, outside systems come last.
- Database, backend and frontend start separately.

## Known gaps

- Shared page styles in `frontend/src/shared/workspace.css` still use the `dash-` prefix from the dashboard.
- Dashboard tables still reference account tables.
- There is no deployment. It needs a target server, a domain and somewhere to keep secrets.
