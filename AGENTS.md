# AGENTS.md

Guidance for AI coding agents working in this repository. Humans should read [CONTRIBUTING.md](CONTRIBUTING.md) first; this file adds the detail an agent needs to make a change that passes review.

## Project

Mountaineer is a .NET library for hill climbing and simulated annealing, built on struct-only generic abstractions so the JIT can specialise the search loop and a run allocates nothing after start-up. `Mountaineer.Testing` is a companion package for statistical quality assertions and committed regression baselines.

## Layout

| Path | What it holds |
| --- | --- |
| `src/Mountaineer/` | Core library: `HillClimbing`, `SimulatedAnnealing`, problem interfaces, cooling, stop rules, `Rng`, options, observers. `Static/` holds the static-problem API; `Internal/` the shared search loop. |
| `src/Mountaineer.Testing/` | Trial runner, statistics, assertions and baselines. |
| `tests/Mountaineer.Tests/` | Core unit tests, including allocation, compile-time and repeatability tests. |
| `tests/Mountaineer.Testing.Tests/` | Tests for the Testing package. |
| `tests/Mountaineer.QualityTests/` | Quality and baseline tests (`Category=Quality`) with baselines in `baselines/`. |
| `benchmarks/` | BenchmarkDotNet suite. |
| `samples/` | Runnable examples (Rastrigin, travelling salesman). |
| `openspec/` | Specs and change proposals (see below). |
| `.agents/skills/` | OpenSpec agent skills. |

## Build and test

The SDK is pinned in `global.json` (10.0.x). Libraries target `net8.0` and `net10.0`, so install both SDKs.

```bash
dotnet build
dotnet test --filter "Category!=Quality"       # unit tests, both target frameworks
dotnet test tests/Mountaineer.QualityTests      # quality and baseline tests
dotnet run -c Release --project benchmarks/Mountaineer.Benchmarks -- --filter '*'
npx --yes @fission-ai/openspec@latest validate --all --strict
```

- Warnings are errors (`TreatWarningsAsErrors`). Fix the cause; add to `NoWarn` only with a comment saying why.
- CI runs the unit tests on Linux, Windows and macOS, the quality tests on Linux only, a pack check (version, release notes, package contents), OpenSpec validation and CodeQL. Make all of them pass.
- Releases are cut by CI from `main`; never push tags. See [docs/releasing.md](docs/releasing.md).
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
- Tests that use randomness use fixed seeds. Statistical assertions go through `Mountaineer.Testing`, not hand-rolled thresholds.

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
