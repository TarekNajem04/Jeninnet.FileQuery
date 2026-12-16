# Global Tool

`dotnet-filequery` is a .NET global tool that exposes the Jeninnet.FileQuery engine in the
terminal. It reads patterns, walks a directory tree, and writes matching paths to standard
output so they can be piped into other commands.

The tool is a thin shell over the library: pattern classification, compilation, and traversal all
come from [Jeninnet.FileQuery](../introduction/overview.md).

---

## Installation

```bash
dotnet tool install --global Jeninnet.FileQuery.Tool
```

Verify the installation:

```bash
dotnet-filequery --version
dotnet-filequery --help
```

### Updating a locally packed build during development

A `dotnet tool update` against a local feed compares versions — and local builds usually
keep the same version number (for example `2.1.0` throughout the whole pre-release).
When the version did not change, the update is a silent no-op and you keep running the
old binary. After re-packing, always uninstall first, then install:

```bash
dotnet pack src/Jeninnet.FileQuery.Tool/Jeninnet.FileQuery.Tool.csproj -c Release
dotnet tool uninstall -g Jeninnet.FileQuery.Tool
dotnet tool install -g Jeninnet.FileQuery.Tool --add-source ./artifacts --version 2.1.0
```

Then confirm the new build is active (`--help` must list the newest flags, e.g. `--config`).
If a new flag is silently ignored or an old behavior persists, this stale-install trap is
the first thing to check.

---

## Basic usage

```bash
dotnet-filequery "**;!*.cs"
```

Patterns follow the engine's GitIgnore-style rule order: each rule ignores matching paths, and a
leading `!` re-includes them. Starting with `**` ignores everything, then `!*.cs` re-includes the
C# files. When no pattern is supplied, every file is returned.

---

## Pattern sources

| Option | Dialect | Notes |
|---|---|---|
| `<patterns>` | Hybrid | Positional; classified automatically. |
| `--patterns` / `-p` | Hybrid | Same behaviour as the positional argument. |
| `--gitignore` | GitIgnore | Applied in order. |
| `--glob` | Glob | Applied in order. |
| `--regex` | Regex | The `r:` prefix is optional. |
| `--dialect <name>` | Forced | `hybrid` (default), `gitignore`, `glob`, or `regex`; applies to every pattern. Cannot be combined with the typed options. |

Multiple patterns are separated with `;`:

```bash
dotnet-filequery --glob "**/*.md;**/*.yml"
```

GitIgnore patterns are ignore rules: a matching rule excludes the path, and a leading `!`
re-includes it. Glob and Regex patterns are inclusion rules: only matching files are returned.
Pick one dialect when a query is meant to be a simple filter, or rely on Hybrid precedence when
mixing them.

A forced dialect applies to every pattern and cannot be combined with the typed options:

```bash
dotnet-filequery --dialect regex "\.Tests\.cs$"
dotnet-filequery --dialect glob "**/*.json"
```

---

## Traversal options

| Option | Description |
|---|---|
| `--root` / `-r` | Root directory; defaults to the current directory. |
| `--no-recursive` | Search only the root directory. |
| `--depth <n>` | Maximum depth; `0` searches the root only. |
| `--ignore-case` | Case-insensitive matching. |
| `--symlinks <policy>` | `ignore` (default), `follow`, or `follow-with-cycle-detection`. |
| `--changed-since <revision>` | Only files changed since a commit, tag, or branch. |
| `--changed-since-date <timestamp>` | Only files changed since an ISO 8601 timestamp. |
| `--no-untracked` | Exclude untracked files from a change-set query. |
| `--explain` | Write per-file include/exclude reasons instead of matching paths. |
| `--ignore-files` | Load root/nested `.gitignore`, `.git/info/exclude`, and optional global rules. |
| `--global-ignore <path>` | Additional global ignore file; requires `--ignore-files`, `--repo`, or `--standard-excludes`. |
| `--standard-excludes` | Exclude the curated junk-directory set; implies ignore-file loading. See [Git Ignore Files](gitignore-files.md). |
| `--repo` | Root the query at the enclosing Git repository and auto-load its ignore files. See [Repository Queries](repository-queries.md). |
| `--safe` | Safe preset: follow links with cycle detection, skip inaccessible entries; an explicit `--symlinks` wins. |
| `--relative` | Emit paths relative to the root instead of absolute paths. |
| `--null` / `-0` | Separate paths with a NUL character instead of a newline. |
| `--count` | Write only the number of matching files. |
| `--json` | Write one JSON object per line with path and metadata; combines with `--explain` and diff-aware queries. |
| `--config <file>` | Load a reusable JSON query profile; explicit flags win. See [Reusable Query Profiles](query-profiles.md). |
| `--watch` | Watch the root and print added/removed/modified matches as files change; runs until Ctrl+C. |
| `--watch-debounce-ms <n>` | Debounce interval in milliseconds for `--watch` (default 250, minimum 1); requires `--watch`. |
| `--copy-to <dir>` | Export matches to a destination directory instead of printing them. |
| `--copy-policy <policy>` | `fail-if-exists` (default), `skip`, or `overwrite`; requires `--copy-to`. |
| `--preserve-timestamps` | Keep source modification times on exported files; requires `--copy-to`. |
| `--max-entries <n>` | Maximum entries examined before failing (safety budget). |
| `--max-bytes <n>` | Maximum total size of matched files before failing (safety budget). |
| `--max-duration-seconds <n>` | Maximum traversal duration in seconds before failing (safety budget). |

`--no-recursive` and `--depth` are mutually exclusive. Ignore-file loading
(`--ignore-files`, `--repo`, `--standard-excludes`) cannot be combined with a forced
non-GitIgnore `--dialect` (`glob`/`regex`); use `hybrid` or `gitignore` instead.

### Repository mode, safe preset, and standard excludes

```bash
# Search the whole repository from any subdirectory
dotnet-filequery --repo "**;!*.cs" --count

# Cycle-safe links without assembling the policy by hand
dotnet-filequery --root . --safe "**"

# Skip VCS metadata, dependencies, and build outputs in one flag
dotnet-filequery --root . --standard-excludes "**"
```

`--repo` resolves `--root` to its enclosing repository and loads global excludes (including
an auto-detected `core.excludesFile`), `.git/info/exclude`, and all `.gitignore` files with
no further configuration. `--safe` bundles `follow-with-cycle-detection`, inaccessible-entry
skipping, and skip-on-error; an explicit `--symlinks` value overrides the link policy.
`--standard-excludes` inserts the curated junk-directory set at the lowest precedence, so
explicit patterns and ignore files always win. See [Repository Queries](repository-queries.md)
and [Git Ignore Files](gitignore-files.md).

### Reusable query profiles

```bash
# Save the recurring query once, run it by name, override per run
dotnet-filequery --config queries/inventory.json
dotnet-filequery --config queries/inventory.json --depth 1
```

Profiles are versionable JSON files holding any query setting; explicitly supplied flags win
over profile values. See [Reusable Query Profiles](query-profiles.md) for the schema and the
documented examples (the minimal and kitchen-sink examples are executed by the test suite).

### Watch mode

```bash
# Print added/removed/modified matches as the tree changes (Ctrl+C to stop)
dotnet-filequery --root . --watch "**;!*.cs"
dotnet-filequery --root . --watch --watch-debounce-ms 1000 "**;!*.cs"
```

Output starts with a `watching: <root>` line, followed by `added:`, `removed:`, and
`modified:` lines (path absolute, or relative with `--relative`). A watcher error (for
example a deleted root) prints an `error:` line and watching continues. With a
change baseline (`--changed-since`), the baseline is resolved once at startup. `--watch`
cannot be combined with `--count`, `--null`, `--json`, `--explain`, or `--copy-to`.

### Exporting matches

```bash
# Copy the matched tree to a staging directory
dotnet-filequery --root . --copy-to C:\staging\drop "**;!*.cs"
dotnet-filequery --root . --copy-to C:\staging\drop --copy-policy overwrite "**;!*.cs"
```

Prints a one-line summary (`copied: N files, M bytes to ...`). The overwrite policy mirrors
the library: `fail-if-exists` (default), `skip`, or `overwrite`. `--copy-to` cannot be
combined with `--count`, `--null`, `--json`, or `--explain`. See
[Exporting Results](exporting-results.md) for the full semantics.

### Git ignore files

```bash
dotnet-filequery --root . --ignore-files
dotnet-filequery --root . --ignore-files --global-ignore ~/.config/git/ignore "**/*.cs"
```

Loaded ignore rules come before positional or `--patterns` rules, so explicit patterns win. When
`--ignore-files` is used without patterns, the tool omits its implicit include-all fallback so the
ignore files can exclude files. See [Git Ignore Files](gitignore-files.md) for precedence details.

### JSON output

```bash
dotnet-filequery --root . --json "**/*.cs"
dotnet-filequery --root . --json --explain "**;!*.cs"
```

`--json` writes newline-delimited objects containing absolute and relative paths, size,
timestamps, attributes, and directory state. It cannot be combined with `--null` or `--count`, and
`--relative` is unnecessary because both path forms are present. See [JSON Output](json-output.md)
for the schema.

---

## Output and pipelines

By default each match is written as an absolute path on its own line:

```bash
dotnet-filequery "**;!*.cs" | while read -r file; do echo "$file"; done
```

Use `--relative` when you want paths relative to the root:

```bash
dotnet-filequery --relative --depth 1 "**;!*.json"
```

Use `--null` with tools that support NUL-separated input, which is safe for paths containing
spaces or newlines:

```bash
dotnet-filequery "**;!*.log" --null | xargs -0 wc -l
```

Use `--count` to print only the number of matches:

```bash
dotnet-filequery --dialect regex "\.Tests\.cs$" --count
```

Use `--explain` to see why every file was included or excluded. The output is tab-separated:

```text
include	src/Engine/FileQueryEngine.cs	Include by GitIgnore pattern.
exclude	bin/Debug/app.dll	Exclude by GitIgnore pattern.
```

`--explain` cannot be combined with `--count` or `--null`. The VS Code extension uses this mode
to render its include/exclude view.

---

## Exit codes

| Code | Meaning |
|---|---|
| `0` | The query completed, whether or not anything matched. |
| `1` | Execution failed (missing root, malformed pattern, IO error). |
| `2` | The command line was invalid. |
| `3` | The `doctor` subcommand found a problem; the `reason:` line names it. |

Errors are written to standard error, so they never contaminate piped output.

---

## Diff-aware queries

`--changed-since` and `--changed-since-date` restrict the query to the files Git reports between
the baseline and the working tree. The root may be a repository subdirectory; change paths are
rebased automatically, and deleted files are never returned.

```bash
dotnet-filequery --changed-since HEAD~5
dotnet-filequery --changed-since origin/main "**;!*.cs" --count
dotnet-filequery --changed-since-date 2026-10-01T00:00:00Z --no-untracked
```

See [Diff-Aware Queries](diff-aware-queries.md) for the full semantics.

---

## Examples

```bash
# All Markdown files under the documentation folder
dotnet-filequery --root docs --glob "**/*.md"

# Every C# file (tests included), relative to the repository root
dotnet-filequery --root . --regex "\.cs$" --relative

# Files one level below the root
dotnet-filequery --depth 1

# Ignore build output and dependency folders
dotnet-filequery --gitignore "bin/;obj/;node_modules/"

# Diagnose an empty result instead of guessing
dotnet-filequery doctor --root . "**;!*.md"

# Reuse a saved query profile
dotnet-filequery --config queries/inventory.json
```

---

## The `doctor` subcommand

When a query returns nothing — or excludes a file you expected — run the same query through
`doctor` for a sectioned diagnosis (root, ignore files, pattern validation with positions,
resolved policy, and a bounded probe) ending in `verdict:` and `reason:` lines:

```bash
dotnet-filequery doctor --root . "**;!*.md" --ignore-files
dotnet-filequery doctor --config queries/inventory.json
```

Exit code `0` means healthy, `2` means invalid usage, and `3` means the diagnosis found a
problem (the `reason:` line names it: `missing-root`, `invalid-pattern`,
`zero-matches-patterns`, `zero-matches-ignored`, `zero-matches-baseline`, `root-empty`,
`probe-error`, `limit-exceeded`).
Unknown flags are rejected instead of being silently treated as patterns. `doctor` accepts
the diagnostic query options directly (`--safe`, `--standard-excludes`, `--depth`,
`--no-recursive`, `--symlinks`, `--ignore-case`, `--repo`, `--config`, `--max-entries`,
`--max-bytes`, `--max-duration-seconds`, `--changed-since`, `--changed-since-date`,
`--no-untracked`, ignore-file options) but rejects the execution modes `--watch` and
`--copy-to`. See [Diagnosing Queries with doctor](doctor.md).

---

## See also

- [Command-Line Integration](cli-usage.md) — embedding the pattern options in your own CLI.
- [Diagnosing Queries with doctor](doctor.md) — troubleshooting empty or surprising results.
- [Reusable Query Profiles](query-profiles.md) — saving and sharing queries as JSON.
- [Repository Queries](repository-queries.md) — rooting queries at the enclosing repository.
- The `Jeninnet.FileQuery.Tool` package README documents the same options for NuGet consumers.
