# AGENTS.md

Guidance for AI coding agents working in this repository. Humans should read [CONTRIBUTING.md](CONTRIBUTING.md) first; this file adds the detail an agent needs to make a change that passes review.

## Project

Mountaineer is a .NET library for hill climbing and simulated annealing, built on struct-only generic abstractions so the JIT can specialise the search loop and a run allocates nothing after start-up. `Mountaineer.Testing` is a companion package for statistical quality assertions and committed regression baselines.

## Layout

The repository holds one library for several languages. Each language has its own top-level folder; specs, docs, CI and the version are shared. Only .NET exists today; a Rust port is specified in `openspec/changes/add-rust-port/`.

| Path | What it holds |
| --- | --- |
| `dotnet/src/Mountaineer/` | Core library: `HillClimbing`, `SimulatedAnnealing`, problem interfaces, cooling, stop rules, `Rng`, options, observers. `Static/` holds the static-problem API; `Internal/` the shared search loop. |
| `dotnet/src/Mountaineer.Testing/` | Trial runner, statistics, assertions and baselines. |
| `dotnet/tests/Mountaineer.Tests/` | Core unit tests, including allocation, compile-time and repeatability tests. |
| `dotnet/tests/Mountaineer.Testing.Tests/` | Tests for the Testing package. |
| `dotnet/tests/Mountaineer.QualityTests/` | Quality and baseline tests (`Category=Quality`) with baselines in `baselines/`. |
| `dotnet/benchmarks/` | BenchmarkDotNet suite. |
| `dotnet/samples/` | Runnable examples (Rastrigin, travelling salesman). |
| `openspec/` | Specs and change proposals, shared by every language (see below). |
| `docs/` | Source of the documentation site, built with Zensical from `zensical.toml`. `docs/releases/` holds release notes and is not part of the site. |
| `VERSION` | The one version for every language's packages. |
| `.agents/skills/` | OpenSpec agent skills. |

## Build and test

Run `dotnet` commands from `dotnet/`, so they pick up the pinned SDK. The SDK is pinned in `dotnet/global.json` (10.0.x). Libraries target `net8.0` and `net10.0`, so install both SDKs.

```bash
cd dotnet
dotnet build
dotnet test --filter "Category!=Quality"       # unit tests, both target frameworks
dotnet test tests/Mountaineer.QualityTests      # quality and baseline tests
dotnet run -c Release --project benchmarks/Mountaineer.Benchmarks -- --filter '*'
cd .. && npx --yes @fission-ai/openspec@latest validate --all --strict
```

- When a change affects users, update the site in `docs/` in the same pull request. See [CONTRIBUTING.md](CONTRIBUTING.md#documentation) for how to preview it and the rules for links and examples.
- Warnings are errors (`TreatWarningsAsErrors`). Fix the cause; add to `NoWarn` only with a comment saying why.
- CI runs the unit tests on Linux, Windows and macOS, the quality tests on Linux only, a pack check (version, release notes, package contents), OpenSpec validation, a strict build of the documentation site and CodeQL. Make all of them pass.
- Releases are cut by CI from `main`; never push tags. All languages share the version in `VERSION` and are released together; never set a version anywhere else. See [docs/releasing.md](docs/releasing.md).
- Rewrite a baseline only when a change is meant to alter search quality: set `MOUNTAINEER_UPDATE_BASELINES` to the baseline name (wildcards allowed, `all` for every one), and say why in the pull request.
- If the official .NET installer is blocked in your environment, install `dotnet-sdk-8.0` and `dotnet-sdk-10.0` from your package manager.

## Specs first (OpenSpec)

Behaviour is defined in [`openspec/`](openspec) using [OpenSpec](https://github.com/Fission-AI/OpenSpec).

- `openspec/specs/<capability>/spec.md` is the agreed behaviour; `design.md` beside it holds design detail, defaults and open questions.
- A change to public behaviour starts as a change in `openspec/changes/<name>/` (proposal, spec delta, design, tasks). Use the skills in `.agents/skills/` (`openspec-propose`, `openspec-apply-change`, `openspec-archive-change`) or the `openspec` CLI.
- Archive a change once it is implemented, so `openspec/specs` stays the source of truth.
- Do not change behaviour the spec does not allow. If the spec is wrong or silent, update it in the same pull request, or record the question in `design.md` and ask.
- Bug fixes and refactors that keep behaviour the same do not need a change proposal.

## Design rules

These are spec requirements, not style preferences. A change that breaks one will be rejected.

- **Struct plug-ins only.** Problems, states, cooling schedules and observers are `struct`s, enforced by generic constraints. Do not add class-based or interface-typed overloads to the hot path.
- **No indirection on the hot path.** No delegates, lambdas, boxing, virtual or interface calls through a reference, LINQ or `params` arrays inside the search loop. Behaviour comes from generic struct type parameters.
- **Zero allocation per iteration.** After start-up a run allocates 0 bytes for every algorithm and variant. `AllocationAndCopyTests` checks this; add a case for any new algorithm or variant.
- **Capabilities fail at compile time.** A variant that needs more from a problem constrains on the matching interface (`IEnumerableNeighbourhood<T>`, `IRandomisable<T>`). Never throw `NotSupportedException` for a missing capability.
- **Minimal copying.** Problems are passed by `ref`, states by `in` or `ref`, observers by `ref`. Working states are created once and reused; large states are copied only on a new best, through `Copy`.
- **Repeatable.** All randomness goes through the struct `Rng` passed by `ref`. Never use `System.Random`, `Guid.NewGuid` or the clock for decisions.
- **Options are `readonly struct`s** with `init` properties; derive variants with `with` expressions.

Check performance-sensitive changes with the benchmarks and quote before and after numbers in the pull request.

## Testing

Mountaineer is a library other people will build on, and `Mountaineer.Testing` exists to make their tests trustworthy, so our own tests are held to the highest bar for reliability. A test must give the same answer on every run, on every OS in CI, on a loaded runner. These rules are review blockers, the same as the design rules.

**Coverage**

- Every spec requirement has a test, and every scenario in `openspec/specs/*/spec.md` maps to one. Name the spec area in the test class summary (`/// <summary>Spec: stopping rules.</summary>`).
- Every bug fix lands with a regression test that fails without the fix.
- Every algorithm and variant has a test in each suite that applies: behaviour (`AlgorithmTests`), repeatability (`RepeatabilityTests`), zero allocation (`AllocationAndCopyTests`) and a quality test with a committed baseline (`dotnet/tests/Mountaineer.QualityTests`).
- Test edge cases on purpose: zero and one iteration, already at the target, NaN and infinite scores, empty or single-element neighbourhoods, both objectives, and the limits of every option.
- A missing capability is tested as a compile error (`CompileTimeTests`), not as a runtime exception.

**Determinism**

- Every test that uses randomness uses a fixed seed. `SeedSource.Random()` is for exploratory runs, never committed tests.
- Assert exact values where the result is deterministic: same seed, same scores, iterations, evaluations and final state. Do not loosen an exact assertion into a range to make it pass.
- Pinned values (such as `RngPins`) are computed independently of this library and say where they came from.
- Statistical assertions go through `Mountaineer.Testing`, not hand-rolled thresholds. Quality budgets are set so about 80% of runs succeed, so a regression in either direction moves the success rate.

**No dependence on time or scheduling**

- Never make a test's outcome depend on wall-clock speed, timers or thread scheduling. CI runners stall threads for seconds.
- Cancel from inside the run, after a set number of evaluations (see `CancelsPartWay`), not with `CancelAfter` or a timer thread.
- Time-limit tests assert that the run stopped for the right reason and within a bounded number of evaluations, never how close it came to the limit.
- Never use `Thread.Sleep` or `Task.Delay` to order events or wait for a result. Where a sleep only nudges timing, force the order some other way too and say so in a comment.
- Give every potentially long run a second, iteration-based stop rule, so a broken stop rule fails the test instead of hanging CI. CI also kills any test session that hangs for 5 minutes (`--blame-hang-timeout`).

**Isolation**

- Tests do not share mutable state. Tests that touch environment variables or the file system go in the `Environment` collection, which runs alone, and use a fresh temp folder (`EnvScope`).
- Allocation tests measure with `GC.GetAllocatedBytesForCurrentThread`, warm up the JIT with one unmeasured pass first, and belong to the `Allocation` collection.
- Tests pass in any order and in parallel; never rely on another test having run first.

**Flaky tests**

- A flaky test is a bug. Find and fix the cause; do not retry, skip, quarantine, widen a tolerance or raise a timeout to hide it.
- Before you push a test that involves timing, threads, the file system or the environment, run the suite at least three times, once with every core busy (for example, a background `while :; do :; done` per core), and say in the pull request that you did.
- If a test fails in CI and you cannot reproduce it, record what you saw in an issue and link it from the pull request; do not re-run CI until it passes.

## Code style

- Follow [`.editorconfig`](.editorconfig): file-scoped namespaces, braces always, four-space indent, LF line endings.
- Start every new `.cs` file with:

  ```csharp
  // Copyright (C) 2026 Mountaineer contributors
  // SPDX-License-Identifier: LGPL-3.0-only
  ```

- Public APIs need XML doc comments (see [Comments](#comments)).
- British spelling in identifiers and docs, matching the existing API (`Neighbour`, `Randomise`, `optimiser`).
- Nullable reference types are on and implicit usings are off; add `using` directives explicitly.

## Comments

All code must follow these rules. Reviewers treat a breach as an `issue`, the same as a style or design rule. They are based on BSD [style(9)](https://man.freebsd.org/cgi/man.cgi?query=style&sektion=9), adapted to C#.

**What to comment**

- **Explain why, not what.** Say what the code cannot: intent, invariants, the reason for an odd choice, and what breaks if someone "simplifies" it. Do not restate the code.
- **Leave it out when the code speaks for itself.** Prefer a clear name or a small method over a comment. Delete comments that repeat the code or have gone stale.
- **Flag subtle code honestly.** If a line is tricky (`Unsafe` casts, JIT-dependent tricks, numerical edge cases, allocation traps), say so, say why it is needed, and point to the test that guards it.
- **Every public API has a contract.** `///` XML docs on every public type and member: what it does, its parameters, return value, exceptions, and any ownership, allocation or threading rules.
- **Write real sentences.** Start with a capital letter, end with a full stop, and fill multi-line comments as paragraphs. Use British spelling.

**How comments look**

```csharp
// Most single-line comments look like this.

/*
 * VERY important single-line comments look like this.
 */

/*
 * Multi-line comments look like this. Make them real sentences. Fill
 * them so they look like real paragraphs.
 */
```

- A comment goes on its own line above the code it describes, indented to match. Use a trailing comment only for a short note on one line or field.
- Use `//` for a single line. Use the block form above for anything longer, and for a single line that a reader must not miss. The two-line licence header is the one exception and stays as `//`.
- Keep lines under about 100 characters.
- Do not commit commented-out code, banner or divider comments, or change logs and author names in comments; git keeps the history.
- Write `TODO` only with a linked issue: `// TODO(#12): Support delta evaluation.`

## Licence and dependencies

The project is `LGPL-3.0-only`. Do not add code copied from elsewhere unless its licence is compatible, and say where it came from. Keep both packages (`Mountaineer`, `Mountaineer.Testing`) free of third-party runtime dependencies; test, benchmark and sample projects may use them.

## Pull requests

- Branch from `main`; keep each pull request to one change.
- Fill in [the template](.github/PULL_REQUEST_TEMPLATE.md), and link the spec or OpenSpec change it implements.
- Use short, imperative commit subjects (for example "Add geometric cooling schedule").
- Do not merge your own pull request, force-push a branch someone else owns, or skip, disable or loosen a test to get CI green.

## Review comments: Conventional Comments

All review comments, from agents and humans, use [Conventional Comments](https://conventionalcomments.org/):

```
<label> [decorations]: <subject>

[discussion]
```

| Label | Use it for |
| --- | --- |
| `praise:` | Something done well. Be specific. |
| `nitpick:` | A trivial preference. Always non-blocking. |
| `suggestion:` | A proposed improvement. Say what and why. |
| `issue:` | A concrete problem. Pair with a suggestion where you can. |
| `todo:` | A small, necessary change. |
| `question:` | Something you are unsure about and need answered. |
| `thought:` | An idea the review sparked. Non-blocking. |
| `chore:` | A process step needed before merge (for example, rerun a baseline). |
| `note:` | Information for the reader. Non-blocking. |

Decorations go in parentheses after the label: `(blocking)`, `(non-blocking)`, `(if-minor)`, or a project area such as `(perf)`, `(spec)`, `(alloc)` or `(api)`. An `issue`, `todo` or `chore` blocks merge unless marked `(non-blocking)`.

Examples:

```
issue (blocking, alloc): This lambda captures `best` and allocates on every iteration.

Pass an `ISearchObserver<TState>` struct by `ref` instead, as the `HillClimbing` overloads do.
```

```
question (spec): Should `Restarts = 0` run once or not at all? The spec doesn't say.
```

```
nitpick (non-blocking): `Neighbor` → `Neighbour`, to match the rest of the API.
```

When you respond to review comments, address each one, and say which you changed and which you didn't, with a reason.
