# Diagnosing Queries with doctor

`dotnet-filequery doctor` answers "why is my file excluded?" and "why did I get zero
results?" with one command. It inspects the root, the ignore files, the patterns, the
resolved policy, and a bounded probe query, then prints a greppable report ending in
`verdict:` and `reason:` lines.

```powershell
dotnet-filequery doctor --root ./src --ignore-files "**/*.cs" "**/*.ts"
```

## Reading the report

```text
root: C:\code\repo\src (exists, repository C:\code\repo)
ignore-files: on
  root .gitignore: 12 rule lines
  nested .gitignore files: 3 files
  info/exclude: missing
  global: C:\shared\global-ignore (4 rule lines)
patterns: 2 valid
policy: case=insensitive, symlinks=ignore, depth=unlimited, dialect=hybrid, recurse=on
probe: match (first: C:\code\repo\src\app.cs)
verdict: healthy
reason: none
```

- **root** — absolute path, whether it exists, and the enclosing repository (if any).
- **ignore-files** — each source with its approximate rule-line count, so you can see at a
  glance which file does the excluding. A nested count covers files below the root only and
  is bounded by the safety budgets. When loading is off the section prints a hint; when the
  standard-excludes preset is on it says so; ancestor `.gitignore` files between the
  repository root and the query root are counted, and global auto-detection names the
  effective file it resolved. Sources the loader must skip — unreadable files and rule
  lines it cannot compile — are tallied in a final `warnings:` line instead of vanishing.
- **patterns** — every effective pattern is compiled through the same compiler the engine
  uses. Each invalid pattern is reported with its position and segment (all of them, in one
  pass), never as a bare "no results".
- **policy** — the resolved case sensitivity, symlink policy, depth, dialect, and recursion,
  so platform defaults are visible instead of assumed. When safety budgets are configured, a
  `limits:` line shows them.
- **probe** — a bounded query (`Take(1)` semantics) proving the configuration finds files.

## Zero-match causes

When the probe finds nothing, `doctor` narrows the cause by re-probing with fewer
constraints and names the culprit:

| reason | meaning | next step |
|---|---|---|
| `missing-root` | the root directory does not exist | verify `--root` |
| `invalid-pattern` | a pattern fails to compile (position shown) | fix the marked position |
| `zero-matches-patterns` | the tree has files, but the patterns match none | check patterns, or run with `--explain` |
| `zero-matches-ignored` | ignore rules exclude everything | review the ignore-files section, or re-include with `!pattern` |
| `zero-matches-baseline` | a `--changed-since` baseline selects nothing | verify the baseline, or drop it |
| `root-empty` | the root contains no files at all | verify `--root` |
| `probe-error` | the probe itself failed (IO, access, Git) | read the reported message |
| `limit-exceeded` | a safety budget (`--max-*`) tripped during the probe | raise or drop the budget; the tree is larger than assumed |

## Exit codes

`0` healthy, `2` invalid command line (same usage contract as queries), `3` the diagnosis
found a problem (the `reason:` line names it).

## Boundaries

- `doctor` respects `--ignore-files`, `--global-ignore`, `--repo`, `--dialect`, `--config`,
  `--safe`, `--standard-excludes`, `--depth`, `--no-recursive`, `--symlinks`, `--ignore-case`,
  `--max-entries`, `--max-bytes`, `--max-duration-seconds`, `--changed-since`,
  `--changed-since-date`, `--no-untracked`, and typed pattern options, so the diagnosis
  reflects the real query configuration. The execution modes `--watch` and `--copy-to` are
  rejected with a usage error.
- The pattern check compiles each pattern exactly as the engine would; rule-line counts are
  approximate display values (blank lines and comments excluded).
