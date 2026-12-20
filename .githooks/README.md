# Git hooks

The same hooks as Magic's. Git runs these once `core.hooksPath` names this folder: `git config core.hooksPath .githooks`,
once per clone.

- `prepare-commit-msg` starts a commit's subject with `type: `, such as `feat: `. The type comes from the branch's
  name (`feature/` gives `feat`, `fix/`, `docs/` and the rest their own word), or from the staged files when they are all
  Markdown, CI or build files.
- `commit-msg` refuses a commit whose subject still doesn't start with `type: `, or has a scope such as
  `feat(server): `. The types are `feat`, `fix`, `refactor`, `docs`, `test`, `build` and `ci`.
