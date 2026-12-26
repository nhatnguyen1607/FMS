# Work handoff

Work is handed over through files, so whoever picks it up sees the whole context.

| File | Purpose | In Git |
| --- | --- | --- |
| `../AGENTS.md` | Rules for all work | Yes |
| `PROGRESS.md` | What is done, what is next, decisions already made | Yes |
| `TASK_TEMPLATE.md` | Copy for each task | Yes |
| `MODULE_TEMPLATE.md` | Copy to `AGENTS.md` inside each new module | Yes |
| `tasks/<number>-<name>.md` | One task | No |
| `reports/<number>-<name>.md` | Result and review of that task | No |

Tasks and reports stay on this computer because the repository is public and they may quote requirements.

## Steps

1. The coordinator copies `TASK_TEMPLATE.md` to `tasks/` and fills in every section. If two modules must talk to each other, their interface is agreed first.
2. The worker is told only: `Read AGENTS.md, then do handoff/tasks/<number>-<name>.md.`
3. The worker edits the allowed files, runs the checks and reports.
4. The coordinator reruns the checks and reads the diff. Important changes also get a review by a second worker, who does not edit files.
5. The coordinator commits and updates `PROGRESS.md`. Every pull request has exactly one commit. Fold local commits together, bring the branch onto the latest `main` and run every check of CI, then push once, when the work is final and approved. If a change is needed before merging, amend that commit and update only the branch of that pull request. Never rewrite `main` or a merged or shared branch.

Tasks that touch the same file run one after another.
