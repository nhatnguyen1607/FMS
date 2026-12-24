# Progress

Update this file in the same commit as the work it describes.

## Done

- Sign-in, permissions and the dashboard, built before this process existed.
- Foundation: handoff files, lint, tests, Git hooks, CI.

## Next

1. Split the existing code into modules. Move shared roles, page frame and styles to `shared`. Replace table creation at startup with migrations.
2. Add the default security layers and the activity history.
3. Build the lecturers module as the model for the others.
4. Build the remaining modules, then the dashboard, then connections to outside systems.

## Decisions

- One backend made of separate modules, each with its own schema and tests.
- Dashboard comes after the modules, outside systems come last.
- Database, backend and frontend start separately.

## Known gaps

- Sign-in and dashboard still import each other in the frontend. The exceptions are listed in `frontend/eslint.config.js`.
- Dashboard tables still reference account tables.
- There is no deployment. It needs a target server, a domain and somewhere to keep secrets.
