# Reusable Query Profiles

Long command lines cannot be saved, shared, or reviewed. A query profile stores the same
query in a versionable JSON file; explicit command-line flags always win over profile
values, and built-in defaults cover the rest.

```powershell
dotnet-filequery --config queries/csharp-inventory.json
dotnet-filequery --config queries/csharp-inventory.json --depth 1   # CLI wins for depth
```

## Creating a profile with PowerShell

```powershell
New-Item -ItemType Directory -Force -Path queries
Set-Content queries/inventory.json '{"root": ".","patterns": ["**", "!*.log"],"ignoreFiles": true,"standardExcludes": true}'
dotnet-filequery --config queries/inventory.json
```

Single-quoted JSON avoids PowerShell interpolating the double quotes. The file above is a
complete, working profile:

```json
{
  "root": ".",
  "patterns": ["**", "!*.log"],
  "ignoreFiles": true,
  "standardExcludes": true
}
```

## Minimal example

```json
{
  "root": "C:/code/repo",
  "patterns": ["**", "!**/*.cs"],
  "ignoreFiles": true
}
```

## Kitchen-sink example

```json
{
  // Whole-repo C# inventory, junk excluded.
  "root": "C:/code/repo",
  "patterns": ["**", "!**/*.cs"],
  "dialect": "hybrid",
  "depth": 5,
  "ignoreCase": false,
  "symlinks": "ignore",
  "relative": true,
  "ignoreFiles": true,
  "standardExcludes": true,
  "safe": true,
  "count": false,
  "jsonOutput": false,
}
```

Comments and trailing commas are allowed. Property names are matched case-insensitively.

## Full structure

Every key is optional. The table shows the JSON type and the built-in default that
applies when neither the profile nor the command line sets the value:

| Key | Type | Default | Command-line equivalent |
|---|---|---|---|
| `patterns` | string[] | match all | positional patterns / `--patterns` |
| `gitignore` | string (`;`-separated) | unset | `--gitignore` |
| `glob` | string (`;`-separated) | unset | `--glob` |
| `regex` | string (`;`-separated) | unset | `--regex` |
| `dialect` | `hybrid`/`gitignore`/`glob`/`regex` | `hybrid` | `--dialect` |
| `root` | string (path) | `.` | `--root` / `-r` |
| `noRecursive` | boolean | `false` | `--no-recursive` |
| `depth` | integer ≥ 0 | unlimited | `--depth` |
| `ignoreCase` | boolean | platform default | `--ignore-case` |
| `symlinks` | `ignore`/`follow`/`follow-with-cycle-detection` | `ignore` | `--symlinks` |
| `relative` | boolean | `false` | `--relative` |
| `nullSeparated` | boolean | `false` | `--null` / `-0` |
| `count` | boolean | `false` | `--count` |
| `changedSince` | string (revision) | unset | `--changed-since` |
| `changedSinceDate` | string (ISO 8601) | unset | `--changed-since-date` |
| `noUntracked` | boolean | `false` | `--no-untracked` |
| `explain` | boolean | `false` | `--explain` |
| `ignoreFiles` | boolean | `false` | `--ignore-files` |
| `globalIgnore` | string (path) | unset | `--global-ignore` |
| `repo` | boolean | `false` | `--repo` |
| `safe` | boolean | `false` | `--safe` |
| `standardExcludes` | boolean | `false` | `--standard-excludes` |
| `watch` | boolean | `false` | `--watch` |
| `watchDebounceMs` | integer ≥ 1 | `250` | `--watch-debounce-ms` |
| `copyTo` | string (path) | unset | `--copy-to` |
| `copyPolicy` | `fail-if-exists`/`skip`/`overwrite` | `fail-if-exists` | `--copy-policy` |
| `preserveTimestamps` | boolean | `false` | `--preserve-timestamps` |
| `maxEntries` | integer ≥ 0 | unlimited | `--max-entries` |
| `maxBytes` | integer ≥ 0 | unlimited | `--max-bytes` |
| `maxDurationSeconds` | integer ≥ 0 | unlimited | `--max-duration-seconds` |
| `jsonOutput` | boolean | `false` | `--json` |

Unknown keys fail the load on purpose, so a typo can never hide silently. There is nothing
else in the schema: no secrets, no credentials — profiles are safe to commit.

## Precedence

1. An explicitly supplied command-line flag (even `--depth 0`).
2. The profile value.
3. The built-in default (`.` for the root, `hybrid` for the dialect, off for switches).

Typed pattern options (`gitignore`, `glob`, `regex`) cannot be combined with a forced
`--dialect`, exactly as on the command line. Command-line patterns as a group replace the
profile's `patterns` array; they do not merge with it. Boolean switches are presence-only on
the command line, so a profile `true` (for example `count`) cannot be turned off by a flag —
set it to `false` in the profile instead.

## Errors

- A missing file, malformed JSON (with line information), or an unknown key fails with
  exit code 2, so typos hide nothing.
- A profile never changes validation: the same dialect, root, ignore-file, and pattern
  rules apply as if the values had been typed.

## Boundaries

- Profiles contain only query settings — no secrets or credentials — and are safe to
  commit. The schema has no field for anything else.
- The loader uses source-generated JSON metadata, so profiles keep working when the
  global tool is published as Native AOT.
