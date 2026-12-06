# Repository Workflow & Git Rules

## 1. Branch Discipline
- **Never commit or push directly to `main`.** All changes must be developed and verified on a dedicated feature branch branched off `main` (e.g., `phase-4`, `P5-03-P5-04`).
- **Verify active branch before editing:** Run `git branch --show-current` and `git status` before modifying any files to confirm you are on the target branch for the requested task.
- **Keep phases isolated:** Do not mix work from different phases or tickets in the same branch or commit. Switch branches only when `git status` shows a clean working tree.
- **New branches:** Always create new feature branches from up-to-date `main` (`git checkout main && git pull origin main && git checkout -b <branch-name>`).

## 2. File Integrity & Safety
- **No placeholders:** Never overwrite existing implementation files with `PLACEHOLDER`, stubs, or truncated code. Always apply targeted edits or output complete, compilable files.
- **No destructive Git commands:** Do not run `git reset --hard`, `git push --force`, or `git clean -fd` without explicit user confirmation.

## 3. Pre-Commit Verification
- Run `dotnet build` to verify there are no compilation errors before committing.
- Run `git diff --stat` before committing to confirm only intended files for the current feature/phase-ticket are modified.
- Write clear, scoped commit messages prefixed with the feature/phase-ticket ID (e.g., `feature1/P4-02: add health check endpoint`).
