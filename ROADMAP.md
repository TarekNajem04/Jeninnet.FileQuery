# Project Roadmap: Jeninnet.FileQuery

This roadmap outlines the strategic direction for **Jeninnet.FileQuery**, focusing on performance, observability, reliability, and ecosystem integration.

---

## 🎯 Vision

To be the fastest, most predictable, and most flexible file discovery engine for the .NET ecosystem, adhering to a zero-allocation matching philosophy.

---

## Phase 1: The "Production-Ready" Foundation (v1.0)

*Goal: Ensure the foundation is immutable, leak-proof, and predictable.*

- [x] **Physical API Immutability**: Refactor `FileQueryOptions` and `PatternInput` to be truly immutable (constructor-based or frozen collections) to ensure thread-safety.
- [x] **Total IO Abstraction**: Complete `IFileSystem` coverage to ensure 100% decoupling from `System.IO`, enabling virtual/mocked filesystem support.
- [x] **Cross-Platform Baseline**: Establish and publish performance benchmarks for Windows, Linux (Ubuntu), and macOS.
- [x] **Matcher Order Optimization**: Ensure that "fail-fast" logic is applied to pattern evaluation to minimize execution time.

---

## Phase 2: The "Observability" Release (v1.1 - v1.3)

*Goal: Provide deep insights into the enumeration and matching process.*

- [x] **Progress Reporting**: Support `IProgress<T>` in `EnumerateFilesAsync` for real-time scan statistics. *(sync progress added in v2.0.0)*
- [x] **Match Diagnostics**: Introduce an optional audit mode to explain why a file was included or excluded.
- [x] **Deep Cancellation**: Ensure `CancellationToken` propagation is verified across all hot paths. *(sync and async; sync overloads added in v2.0.0)*
- [x] **Enhanced Error Recovery**: Provide configurable strategies for handling IO errors (`Skip`, `Retry`, `Abort`).
- [x] **Pattern Validation Framework**: Implement early detection and reporting for malformed patterns.
- [x] **Improved Path Validation**: Enhance `FileQueryValidator` for eager path structure validation.
- [x] **OpenTelemetry Integration**: Export metrics and spans for structured observability. *(not implemented in v1.x; delivered for v2.0.0)*
- [x] **AOT Compilation Validation Pipeline**: Establish strict Native AOT compatibility checks in CI to ensure zero-reflection guarantees remain unbroken. *(not implemented in v1.x; delivered for v2.0.0)*
- [x] **Roslyn Analyzers for Pattern Validation**: Provide design-time warnings and code fixes for malformed GitIgnore, Glob, or Regex patterns. *(not implemented in v1.x; delivered for v2.0.0)*

---

## Phase 3: The "Quality & Infrastructure" Release (v1.4)

*Goal: Elevate code quality, documentation coverage, and test infrastructure.*

- [x] **Assertion Library Extraction**: Extract shared test infrastructure into `Jeninnet.Testing.Assertions` v1.0.0, a reusable, well-documented assertion library with fluent `.Should()` syntax. *(superseded in v2.0.0 by the standalone `Jeninnet.Assertions` package; the local project was removed)*
- [x] **XML Documentation Completion**: Add missing XML doc elements (`<param>`, `<exception>`, `<returns>`) across all source files; eliminate all CS1591 and RCS1141 warnings.
- [x] **Enum Hygiene**: Add explicit underlying values to all enum members to maintain binary compatibility.
- [x] **Test Migration**: Replace `TestAssertEx.*` with fluent `.Should()` assertions across 90+ test files.
- [x] **Code Quality Modernization**: Adopt collection expressions, fix minor source issues, and eliminate all analyzer warnings.
- [x] **Editorconfig Refinement**: Enable Roslynator analyzers at warning severity and align style settings.

---

## Phase 4: The "Performance Engineering" Release (v1.5)

*Goal: Establish a measured, predictable, and allocation-conscious traversal engine for large-scale datasets.*

### Performance Engineering

- [x] **Large-Scale Performance Baseline**: Establish a reproducible evaluation workflow using datasets containing up to 1,000,000 files and 4,096 directories.
- [x] **Filesystem Enumeration Optimization**: Eliminate redundant per-entry filesystem attribute lookups by consuming attributes directly from .NET filesystem enumeration.
- [x] **Relative Path Allocation Reduction**: Replace per-entry relative-path string construction with a reusable `ArrayPool<char>`-backed buffer.
- [x] **GitIgnore Suffix Fast Path**: Add literal-suffix rejection for eligible wildcard GitIgnore patterns before recursive matching.
- [x] **Performance Investigation**: Profile traversal, matching, allocation, and filesystem enumeration costs using measured large-scale workloads.
- [x] **Performance Stop-Gate**: Identify the remaining dominant cost as .NET/BCL and operating-system filesystem enumeration and stop further optimization where additional native or platform-specific complexity would not provide sufficient value.

### Validation

- [x] **Large Dataset Validation**: Validate traversal against a reproducible 1,000,000-file dataset.
- [x] **Match Stability**: Verify stable match results across optimization phases for equivalent queries.
- [x] **Allocation Measurement**: Measure and document allocation behavior across the traversal hot path.
- [x] **Regression Coverage**: Add focused tests for the optimized traversal and relative-path buffering paths.
- [x] **API Stability**: Preserve the existing public API and matching semantics throughout the optimization cycle.
- [x] **Build and Quality Gates**: Maintain successful builds, test suites, analyzer checks, and formatting verification throughout the cycle.

### Outcome

The v1.5 performance cycle is complete.

The remaining dominant cost is associated with .NET/BCL filesystem enumeration and underlying operating-system filesystem operations. Further native enumeration work is intentionally outside the scope of v1.5 because the measured benefit does not justify the additional platform-specific complexity and maintenance risk.

The resulting performance measurements and engineering decisions are documented under `docs/performance/`.

---

## Phase 5: The "Ecosystem" Roadmap (v2.x+)

*Goal: Broaden adoption through tooling, integrations, and specialized developer workflows.*

- [x] **Dotnet Global Tool**: Release `dotnet-filequery` CLI for terminal-based file discovery and piping. *(v2.0.0)*
- [x] **IDE Extensions**: Create Visual Studio and VS Code extensions for real-time pattern testing and visualization. *(VS Code shipped; Visual Studio deferred as a follow-up)*
- [x] **Diff-Aware Queries**: Support incremental scans that only process files changed since a specific Git commit or timestamp. *(v2.0.0)*
- [x] **Developer Tooling SDK**: Expose selected tokenizers and classifiers for use by other build-tool authors. *(v2.0.0)*
- [x] **Ecosystem Integrations**: Explore integrations with build systems, development tooling, CI/CD workflows, and repository analysis tools. *(inventory + GitHub Action prototype)*

---

## Phase 5.5: Pre-v2.0.0 Hardening (credibility & capability)

*Goal: Make the published claims true, close the highest-value capability gaps, and raise the
adoption ceiling before v2.0.0. Every item is free of paid services and new runtime dependencies
unless stated.*

### Credibility (P0 — required before v2.0.0)

- [x] **Claims audit**: reconcile the README and roadmap with the code, qualify the
  performance/cancellation claims, and re-audit the three Phase 2 statuses below.
- [x] **OpenTelemetry instrumentation**: `ActivitySource` for query spans and `Meter` for
  entries/scanned/matched counters and duration, with tests and documentation. No external
  OpenTelemetry package is required; consumers attach exporters.
- [x] **Roslyn analyzers for pattern validation**: design-time diagnostics and code fixes for
  malformed pattern literals; package, document, and test them.
- [x] **AOT validation pipeline**: publish and run a Native AOT sample in CI on .NET 10, with
  trimming/AOT warnings as errors.

### One-pass results (P1 — highest user value)

- [x] **Entry metadata and filters**: `FileQueryEntry` (`Length`, `CreationTimeUtc`,
  `LastWriteTimeUtc`, `Attributes`, `IsDirectory`) with `ExecuteEntries()` and
  `MinSize`/`MaxSize`/`ModifiedAfter`/`ModifiedBefore`/`AttributesToSkip`. The enumeration already
  carries this data, so no extra syscalls.
- [x] **Directory results**: opt-in directory matches, with documented interaction with
  directory-only patterns and pruning.
- [x] **Single-path matcher**: public `IsMatch(string)`/`IsMatch(ReadOnlySpan<char>)` and
  `Explain(path)` over a compiled pattern set, for linters and IDE plugins.
- [x] **CLI `--json` output**: path + metadata for scripts and pipelines.

### Ecosystem and parity (P1/P2)

- [x] **`.gitignore` file ingestion**: root, nested, `.git/info/exclude`, and optional global
  excludes, with Git-accurate scoping and negation.
- [x] **`IFileProvider` adapter package**: query an `IFileProvider` (ASP.NET Core, Razor,
  static files, in-memory providers).
- [x] **Sync cancellation and progress**: `Execute(query, CancellationToken)` and sync progress
  parity with the async API.
- [x] **Brace expansion** `{a,b}` for glob patterns, with escaping rules and tests.
- [x] **Multiple roots**: query several directories in one pipeline with deterministic order.
- [x] **Validation error positions**: surface the offending index/segment in
  `PatternException`/Tooling diagnostics.
- [x] **MSBuild task and SARIF exporter**: evaluation-time validation and code-scanning output.

---

## Platform Support Policy

- **v2.0.0 targets .NET 10.0 only.** .NET 8 reaches end of support on 2026-11-10 and .NET 9 on 2026-05-12, so neither is added as a package target. A `net8.0` target is technically feasible (one `GetAlternateLookup` fallback) but would extend support beyond Microsoft's lifecycle and add a permanent verification matrix.
- **v2.1.0 adds .NET 11.** It multi-targets `net10.0;net11.0`, keeps .NET 10 LTS as the baseline, and still does not target .NET 8/9.
- **No `netstandard2.0` or .NET Framework runtime targets.** The engine relies on spans, `IAsyncEnumerable`, `GeneratedRegex`, and modern file enumeration; supporting them would be a rewrite. The Roslyn analyzer/code-fix package is the documented exception: it targets `netstandard2.0` so it can load in the Roslyn host.

---

## Phase 6: The ".NET 11" Release (post-v2.0.0)

*Goal: Adopt .NET 11 as it ships while keeping the .NET 10 LTS baseline and the current quality bar.*

- [x] **Multi-target libraries and tool**: `net10.0;net11.0` for the core, CommandLine,
  DependencyInjection, FileProviders, Tooling, and the global tool. The Build package remains a
  build-time `net10.0` task; the analyzer packages remain `netstandard2.0` for the Roslyn host.
- [x] **CI matrix**: build and test both target frameworks on Windows, Linux, and macOS
  (`dotnet test` runs every TFM; soak/AOT cover both TFMs explicitly; synthetic benchmarks stay net10.0-only until BenchmarkDotNet ships .NET 11 support).
- [x] **AOT and trimming validation on .NET 11**: the smoke host publishes and runs with
  `PublishAot` on both `net10.0` and `net11.0`, with trimming warnings as errors.
- [x] **Package validation and documentation**: both targets validated via pack-asset comparison;
  framework badges, README, and the supported-frameworks policy updated.

> Capability opportunities beyond the roadmap (entry metadata, `.gitignore` ingestion, single-path matching, and others) are analysed in [`docs/articles/library-capability-review.md`](docs/articles/library-capability-review.md).

---

## v2.1.0 (in progress — this branch)

*Goal: finish the measurements/features left open after v2.0.0 plus six filesystem
simplifications, on the net10.0;net11.0 baseline.*

- [x] **Performance re-baseline on .NET 11 — soak** *(moved from Phase 6)*: soak reference
  recorded on .NET 11.0.1 (PASS, 0.06 MB growth); history entry added to
  `runtime-evolution.json`. The synthetic benchmark refresh is tracked under
  [Future Performance Work](#future-performance-work) — it waits on BenchmarkDotNet
  shipping .NET 11 support (0.15.8 crashes on the net11.0 toolchain).
- [x] **Watch mode** *(moved from Deferred; implemented in v2.1)*: `FileSystemWatcher`-backed
  continuous queries with debounce, documented event-loss semantics, and timing-tolerant tests.
  Physical filesystems only. See [Watch Queries](docs/guides/watch-queries.md).
- [x] **Repository-aware entry point** *(implemented in v2.1)*:
  `FromRepository` finds the repo root and auto-loads excludes incl. `core.excludesFile`;
  `--repo` CLI flag. See `docs/guides/repository-queries.md`.
- [x] **Safe traversal preset** *(implemented in v2.1)*:
  `WithSafeDefaults()` + `--safe` over the `Follow` cycle footgun.
- [x] **Standard excludes preset** *(implemented in v2.1)*:
  opt-in low-precedence junk-dir set.
- [x] **`filequery doctor`** *(implemented in v2.1)*: sectioned diagnosis
  for "why excluded / why zero results" (exit 0/2/3). See `docs/guides/doctor.md`.
- [x] **Result materialization** *(implemented in v2.1)*: safe copy-only `CopyTo` tree
  export with explicit overwrite policy, dry-run counts, progress, and cancellation without
  partial files; batches scope by `RootPath`. See `docs/guides/exporting-results.md`.
- [x] **Reusable query profiles** *(implemented in v2.1)*: versionable
  `--config` JSON profiles with CLI-overrides-file precedence.

---

## Hardening backlog (proposed — correctness and parity improvements)

*Goal: close the known debts from `TECHNICAL_DEBT.md` / `RISKS_AND_ISSUES.md` / `TODO.md`
before broadening scope further. Detailed tracking is kept internally; breaking items are
staged for a future major.*

- [x] **Anchor/invariant consolidation** — one anchor resolver, one `**` invariant.
- [x] **Bound Glob backtracking** — pathological patterns get a documented bound.
- [x] **`WithSymlinkPolicy` convenience** + `Follow` hazard guardrail path.
- [x] **Honest DI registrations** — wire the pipeline or remove the dead registrations.
- [x] **CLI parity** — `--watch`, `--copy-to`, diagnostic `doctor` options (incl. change baseline and safety budgets).
- [x] **Wildcard ancestor rebasing** for deeper Git roots.
- [x] **Dead scaffolding removal** (internal removed; public types obsolete for next major).
- [x] **Safety budgets** — opt-in entries/bytes/duration caps with loud failure.
- [x] **Aggregated validation errors** — every invalid pattern reported in one pass.
- [x] **CI/test hardening** — samples executed in CI, SHA-pinned actions, shared validation corpus.
- [x] **`CopyTo` polish** — opt-in timestamp preservation + async overloads with sync parity.

---

## Future work — next major (v3.0.0)

Breaking changes deliberately staged out of the v2.x line. Each item is tracked in its own
task so the major's scope cannot be forgotten at planning time:

- [ ] **Validator exception contract** — normalize `InvalidOperationException` to argument
  exceptions (with parameter names) for null/blank root and null options.
- [ ] **Cycle-safe `Follow` semantics** — `SymlinkPolicy.Follow` gains cycle detection
  (the v2.1 analyzer guardrail `JNQ1002` becomes obsolete).
- [ ] **Remove obsolete public types** — `CanonicalPattern`, `CanonicalPatternSet`,
  `PatternSyntaxException`, and `TokenKind` (obsoleted in v2.1).

---

## Deferred Capability Work (post-v2.0.0)

The following work was evaluated and deliberately left out of v2.0.0. It is tracked in its own
group so it cannot be mistaken for release scope.

- [x] **Watch mode** *(moved to the v2.1.0 scope above; completed there)*:
  `FileSystemWatcher`-backed continuous queries. Prerequisites (entry metadata, single-path
  matching, `.gitignore` ingestion) are complete. See [Watch Queries](docs/guides/watch-queries.md).

---

## Future Performance Work

Performance optimization remains an ongoing engineering concern, but future work will be driven by measured evidence rather than speculative optimization.

Potential future investigations include:

- [x] **Cross-Platform Performance Validation**: Compare large-scale traversal behavior on Windows, Linux, and macOS. *(completed; see the cross-platform baseline)*
- [x] **Long-Running Stability Validation**: Validate traversal behavior under repeated large-scale execution. *(completed; see the soak report)*
- [x] **Runtime Evolution Tracking**: Re-evaluate BCL filesystem enumeration performance as newer .NET runtimes become available. *(completed; tracked by `check-runtime.ps1` and the runtime-evolution record)*
- [x] **Native Enumeration Research**: Revisit native or platform-specific enumeration only if future measurements demonstrate a sufficiently large benefit to justify the complexity. *(rejected with measurements; see `docs/performance/native-enumeration-research.md`)*
- [ ] **Synthetic performance re-baseline on .NET 11**: refresh `docs/performance/cross-platform-baseline.json` with net11.0 synthetic benchmark runs. Blocked until BenchmarkDotNet ships .NET 11 support (0.15.8 crashes on the net11.0 toolchain); the scheduled/local matrix stays on net10.0 meanwhile. The net11 soak reference is already recorded (see v2.1.0 above).

Future performance work is not part of the v1.5 release scope.
