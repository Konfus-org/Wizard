# AI Agent Guidelines

How agents work in this repository. Wizard follows the rules of the Magic repository, with the changes below. The
skills are in Magic's [`docs/skills/`](../Magic/docs/skills): read a skill's `SKILL.md` and follow it when its trigger
fits.

## Branches and Merges

This is a hard rule. Each agent, skill and worker obeys it. No skill or plugin overrides it.

- **One effort, one root branch.** An effort of more than one slice, such as a slice list or a group of parallel
  workers, gets one root branch from the main checkout's branch before its first slice. Each slice and each worker
  branches from the root with `--track`, and merges back into the root. A request of one slice is its own branch and
  needs no root.
- **Pull, do not merge.** A branch can pull the main checkout's branch into itself at any time. Nothing merges into
  the main checkout's branch while the work goes on: not after a slice, a review or a fix, and not because a skill
  says to finish a branch.
- **One merge at the end.** When the work is complete and settled, the session that owns the branch (the coordinator,
  or the session that ran the slices) does these steps:
  1. Pulls the main checkout's branch into its branch, and resolves the conflicts.
  2. Builds, and runs the checks of its slices.
  3. Asks the user if it can merge, and waits for a yes.
  4. In the main checkout, runs `git merge --no-ff <branch>` one time. Then it removes the branch's worktree and
     branch.
- **Never push.**

## Commits

- The subject starts with `type: `, as in `fix: `. The git hooks in `.githooks/` write the type from the branch's
  name. Types: `feat`, `fix`, `refactor`, `docs`, `test`, `build`, `ci`. Never add a scope.
- Commit on your own branch as often as it helps. Only the merge into the main checkout's branch waits for the user.
- No co-author lines, and nothing in code, comments, commit messages or branch names that hints the work was
  generated.

## Code and Docs

- Follow `.editorconfig` and the analyzer rules in `Directory.Build.props`. They match Magic's.
- Make the smallest change that works. Do not write tests unless asked.
- Write docs, comments and replies to the user with Magic's
  [ste-docs skill](../Magic/docs/skills/ste-docs/SKILL.md).
