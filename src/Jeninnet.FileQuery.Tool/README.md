# Jeninnet.FileQuery.Tool

`dotnet-filequery` is a terminal file discovery tool built on the
[Jeninnet.FileQuery](https://github.com/TarekNajem04/Jeninnet.FileQuery/blob/main/src/Jeninnet.FileQuery/README.md) engine. It matches GitIgnore, Glob, and
Regex patterns and streams the results to standard output so they compose with the rest of your
shell tooling.

## Installation

```bash
dotnet tool install --global Jeninnet.FileQuery.Tool
```

Update an existing installation:

```bash
dotnet tool update --global Jeninnet.FileQuery.Tool
```

When testing a locally packed pre-release, note that `update` compares versions: if the
local build kept the same version number, the update is a silent no-op and the old binary
keeps running. Uninstall first, then install from the local feed:

```bash
dotnet pack src/Jeninnet.FileQuery.Tool/Jeninnet.FileQuery.Tool.csproj -c Release
dotnet tool uninstall --global Jeninnet.FileQuery.Tool
dotnet tool install --global Jeninnet.FileQuery.Tool --add-source ./artifacts --version 2.1.0
```

## Usage

```text
dotnet-filequery [<patterns>...] [options]
```

When no pattern is supplied, every file under the root is returned. Patterns use the engine's
GitIgnore-style rule order: a rule ignores matching paths, and a leading `!` re-includes them.
Start with `**` to ignore everything and re-include what you want:

```bash
# Every C# file in the current directory tree
dotnet-filequery "**;!*.cs"

# Markdown files under ./docs
dotnet-filequery --root ./docs --glob "**/*.md"

# Regex dialect, only the count
dotnet-filequery --dialect regex "\.Tests\.cs$" --count

# Paths relative to the root, one level deep
dotnet-filequery --relative --depth 1 "**;!*.json"

# NUL-separated output for xargs
dotnet-filequery "**;!*.log" --null | xargs -0 wc -l
```

## Options

| Option | Default | Description |
|---|---|---|
| `<patterns>` | every file | Positional patterns; each value may hold multiple `;`-separated patterns. |
| `-p`, `--patterns <value>` | | Same as the positional argument, for scripts that prefer an option. |
| `--gitignore <value>` | | GitIgnore-style patterns applied in order. |
| `--glob <value>` | | Glob-style patterns applied in order. |
| `--regex <value>` | | Regular-expression patterns; the `r:` prefix is optional. |
| `-r`, `--root <path>` | current directory | Root directory to search. |
| `--dialect <name>` | `hybrid` | Force one dialect: `hybrid`, `gitignore`, `glob`, or `regex`. |
| `--no-recursive` | off | Search only the root directory. |
| `--depth <n>` | unlimited | Maximum recursion depth (`0` searches the root only). |
| `--ignore-case` | platform default | Match without case sensitivity. |
| `--symlinks <policy>` | `ignore` | `ignore`, `follow`, or `follow-with-cycle-detection`. |
| `--relative` | off | Emit paths relative to the root. |
| `-0`, `--null` | off | Separate paths with a NUL character instead of a newline. |
| `--count` | off | Write only the number of matching files. |
| `--changed-since <revision>` | | Limit the query to files changed since a commit, tag, or branch. |
| `--changed-since-date <timestamp>` | | Limit the query to files changed since an ISO 8601 timestamp. |
| `--no-untracked` | off | Exclude untracked files from a change-set query. |
| `--ignore-files` | off | Load root/nested `.gitignore` files and `.git/info/exclude`. |
| `--global-ignore <path>` | | Add an optional global Git ignore file; requires `--ignore-files`, `--repo`, or `--standard-excludes`. |
| `--standard-excludes` | off | Exclude the curated junk-directory set; implies ignore-file loading. |
| `--repo` | off | Root the query at the enclosing Git repository and auto-load its ignore files. |
| `--safe` | off | Follow links with cycle detection and skip inaccessible entries. |
| `--config <file>` | | Load a reusable JSON query profile; explicit flags win. |
| `--watch` | off | Watch the root; prints a `watching:` line, then added/removed/modified matches until Ctrl+C. |
| `--watch-debounce-ms <n>` | 250 | Debounce interval in milliseconds (minimum 1); requires `--watch`. |
| `--copy-to <dir>` | | Export matches to a destination directory instead of printing them. |
| `--copy-policy <policy>` | `fail-if-exists` | `fail-if-exists`, `skip`, or `overwrite`; requires `--copy-to`. |
| `--preserve-timestamps` | off | Keep source modification times on exported files; requires `--copy-to`. |
| `--max-entries <n>` | unlimited | Maximum entries examined before failing (safety budget). |
| `--max-bytes <n>` | unlimited | Maximum total size of matched files before failing (safety budget). |
| `--max-duration-seconds <n>` | unlimited | Maximum traversal duration in seconds before failing (safety budget). |
| `--json` | off | Write newline-delimited JSON objects with entry metadata; conflicts with `--null` and `--count`. |
| `--explain` | off | Write one line per file with its include/exclude outcome and reason instead of paths. |

```bash
# Repository-aware search from any subdirectory
dotnet-filequery --repo "**;!*.cs" --count

# Saved, shareable queries
dotnet-filequery --config queries/inventory.json

# Watch for changes, or export matches to a staging directory
dotnet-filequery --watch "**;!*.cs"
dotnet-filequery --copy-to C:\staging\drop --copy-policy overwrite "**;!*.cs"
```

Patterns supplied through `--gitignore`, `--glob`, or `--regex` are typed explicitly and cannot be
combined with a forced `--dialect`.

## Diff-aware queries

`--changed-since` and `--changed-since-date` restrict the query to the files Git reports between
the baseline and the working tree. Untracked files count as added unless `--no-untracked` is
supplied; deleted files are never returned because they no longer exist.

```bash
# Everything that changed since the last five commits
dotnet-filequery --changed-since HEAD~5 --relative

# Only changed C# files
dotnet-filequery --changed-since origin/main "**;!*.cs"

# Changes since a date, ignoring untracked files
dotnet-filequery --changed-since-date 2026-10-01T00:00:00Z --no-untracked
```

The root may be a subdirectory of the repository; change paths are rebased onto it automatically.
See the [diff-aware guide](https://github.com/TarekNajem04/Jeninnet.FileQuery/blob/main/docs/guides/diff-aware-queries.md) for the full semantics.

## Explaining matches

`--explain` replaces the match list with one tab-separated line per file:

```text
include	src/Engine/FileQueryEngine.cs	Include by GitIgnore pattern.
exclude	bin/Debug/app.dll	Exclude by GitIgnore pattern.
```

The first field is `include` or `exclude`, the second is the path relative to the root, and the
third is the reason reported by the engine (including the responsible pattern kind). Directories
are not reported. `--explain` cannot be combined with `--count` or `--null`.

This is the mode used by the [VS Code extension](https://github.com/TarekNajem04/Jeninnet.FileQuery/blob/main/docs/guides/ide-extension.md).

## Diagnosing queries

`dotnet-filequery doctor` explains empty or surprising results with a sectioned report
(root, ignore files, pattern positions, resolved policy, bounded probe) and a
machine-readable `reason:` line. Exit `0` means healthy, `2` invalid usage, `3` a diagnosed
problem (`missing-root`, `invalid-pattern`, `zero-matches-patterns`, `zero-matches-ignored`,
`zero-matches-baseline`, `root-empty`, `probe-error`, `limit-exceeded`):

```bash
dotnet-filequery doctor --root . "**;!*.md" --ignore-files
dotnet-filequery doctor --config queries/inventory.json
```

See the [doctor guide](https://github.com/TarekNajem04/Jeninnet.FileQuery/blob/main/docs/guides/doctor.md)
and the [query profiles guide](https://github.com/TarekNajem04/Jeninnet.FileQuery/blob/main/docs/guides/query-profiles.md).

## Output and exit codes

- Paths are absolute by default, one per line, in deterministic traversal order.
- `--relative` makes them relative to the root; `--null` separates them with `\0`.
- `--count` writes a single number.
- Exit code `0` means the query completed (even when nothing matched), `1` means execution failed,
  and `2` means the command line was invalid. `doctor` additionally returns `3` when it finds
  a problem (see above).
- Usage and error messages go to standard error, so piping standard output stays clean.

## Related packages

- [Jeninnet.FileQuery](https://github.com/TarekNajem04/Jeninnet.FileQuery/blob/main/src/Jeninnet.FileQuery/README.md) — the matching engine.
- [Jeninnet.FileQuery.CommandLine](https://github.com/TarekNajem04/Jeninnet.FileQuery/blob/main/src/Jeninnet.FileQuery.CommandLine/README.md) — the
  `System.CommandLine` integration used by this tool.

## License

MIT — see [`LICENSE`](https://github.com/TarekNajem04/Jeninnet.FileQuery/blob/main/LICENSE).
