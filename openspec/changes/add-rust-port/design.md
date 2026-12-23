# Design

## Context

See [proposal.md](proposal.md) for motivation. The .NET implementation in `dotnet/` is complete and its behaviour is specified in [`core`](../../specs/core/spec.md) and [`testing`](../../specs/testing/spec.md). `VERSION` at the root already feeds the .NET packages, and CI and the Release workflow already run from the root.

A throwaway Rust sketch (rustc 1.97, x86-64 Linux, not committed) checked the main assumption, that one set of baselines can serve both languages. With the .NET algorithms' draw order copied exactly, it gave:

| Check | .NET | Rust sketch |
| --- | --- | --- |
| First three outputs for seed 42 | `RngPins.Seed42` | identical |
| `first-improvement-smooth-line`: success rate, median evaluations | 0.78, 295 | 0.78, 295 |
| `annealing-rugged-line`: success rate, median iterations to converge | 0.84, 1066 | 0.84, 1066 |

It also confirmed that a `dyn` problem and a missing capability trait are both compile errors with plain generic bounds. The other baselines were not tried.

## Goals / Non-Goals

**Goals:**

- Idiomatic Rust that a Rust user would not guess was a port.
- One place to look for expected behaviour, whichever language fails.

**Non-Goals:**

- Bindings. This is a native implementation, not a wrapper around the .NET library or a C ABI.
- `no_std`. Time limits need a clock; it can be considered later without breaking the API.
- Matching type and function names across languages. Names follow each language's conventions, in British spelling (`neighbour`, `randomise`).

## Decisions

### Layout

```
VERSION
conformance/
  baselines/            moved from dotnet/tests/Mountaineer.QualityTests/baselines/
  vectors/              golden run vectors, JSON
dotnet/
rust/
  Cargo.toml            workspace; shared version, edition and lints
  mountaineer/
  mountaineer-testing/
openspec/
```

Baselines move because neither language owns them. The .NET default folder (next to the test project) is public behaviour and stays; only our own quality tests point elsewhere, through the existing `InFolder` option.

### How .NET concepts map

| .NET | Rust | Why |
| --- | --- | --- |
| `struct` constraints | Generic parameters with trait bounds, implicitly `Sized` | Rust monomorphises every generic, so there is no value-type rule to enforce. The `Sized` bound rejects `dyn`. |
| `IProblem<TState>` | `trait Problem { type State; … }` | One problem has one state type, so an associated type saves an annotation on every call. |
| `Copy(in, ref)` | `fn copy(&self, source: &Self::State, destination: &mut Self::State)`, plus a `Clone` bound to create working states | `Clone` allocates at start-up; `copy` reuses buffers. Named separately from the `Copy` trait in the docs. |
| Capability interfaces | Subtraits of `Problem` | Same compile-time failure. |
| Static problem API | Not needed | A unit struct is already zero-size. |
| Overloads | One function per algorithm, plus one taking a schedule, `Rng` and observer | Rust has no overloading. |
| Options with 0 as default | Structs with `Default` and `Option` fields | 0 as "default" is a workaround for C# struct defaults. |
| Exceptions | `Result<SearchResult, OptionsError>` | Bad options are recoverable. |
| `CancellationToken` | `Option<&AtomicBool>` on the stop rule | Standard library only and usable with scoped threads. The borrow puts a lifetime on `Stop`, which is elided in ordinary use. |
| `RunAsync` | A blocking `run()` using scoped threads | The work is CPU-bound, and an async runtime would be a dependency. |

### Parity rests on draw order, tested by vectors

Baselines alone are too weak to prove parity: they are statistical, so a small divergence passes. Exact vectors catch it at the first wrong draw. The vectors are generated once from the .NET implementation, reviewed, and then treated as the contract; both languages read the same files.

Annealing is left out of the exact vectors because `exp`, `ln` and `pow` are not correctly rounded and differ between maths libraries. The sketch matched on Linux, but promising it would make a libm update a breaking change. *Alternative considered:* ship our own `exp` in both languages. Rejected: slower, and it would change .NET results for no user benefit.

Neither compiler fuses a multiply and an add unless asked to, so results stay exact as long as `mul_add` and `Math.FusedMultiplyAdd` are not used in the algorithms.

### Config hash

The hash covers JSON text that .NET's serialiser produces, including its number formatting and the capitalised objective (`Minimise`, although the file itself says `minimise`). Rust must reproduce that text byte for byte. The canonical form will be written down in the `testing` design, and vectors for it added, before the Rust side is built. Integers and short decimals format the same in both languages; the vectors must also cover very large and very small scores, where they may not.

### Dependencies

`mountaineer` has none. `mountaineer-testing` needs JSON and SHA-256, which Rust's standard library lacks, so it uses `serde`, `serde_json` and `sha2` (all MIT or Apache-2.0). `AGENTS.md` currently bans third-party runtime dependencies in both packages, so its wording changes to allow these for the Rust testing crate only. It is a dev-dependency for its users, so nothing reaches their shipped binaries. *Alternative considered:* hand-written JSON and SHA-256. Rejected: more code to get wrong for no gain to users.

### Licence

Both crates are `LGPL-3.0-only WITH LGPL-3.0-linking-exception` (John, 2026-12-22). Rust links statically, and section 4 of the plain LGPL would then ask a closed-source application to supply what is needed to relink it with a modified Mountaineer. The exception waives that duty and keeps copyleft on Mountaineer itself, which is the aim the project already states. The .NET packages stay `LGPL-3.0-only`. *Alternatives considered:* `MPL-2.0`, rejected because it gives the two languages unrelated licences; plain LGPL, rejected because of the relinking duty.

The exception's text ships with each crate, and contributions to `rust/` are made under the same expression.

### Testing the Rust rules

| Rule | How it is tested |
| --- | --- |
| Zero allocation | A counting global allocator in an integration test of its own |
| Compile errors | `trybuild` cases, run on one pinned toolchain because messages change |
| No `unsafe` | `#![forbid(unsafe_code)]` |
| Style and docs | `cargo fmt --check`, `cargo clippy -- -D warnings`, `#![deny(missing_docs)]` |

### Release

The workspace manifest must contain a literal version, so CI checks that it equals `VERSION`. For a manual pre-release the Release workflow writes the suffixed version into the manifest before packaging, as `-p:Version` does for .NET. The `.crate` files are attached to the same GitHub release. Publishing to crates.io is off until a repository variable enables it, like NuGet, and uses trusted publishing.

Registries cannot be updated atomically. The workflow packs and checks everything before publishing anything, and each publish step can be rerun safely.

## Risks / Trade-offs

- **[Every behaviour change costs twice]** → Accepted as the price of parity. The vectors make it obvious when the second half is missing.
- **[Lockstep produces empty releases]** A version may contain no changes for one language. → Say so in the release notes.
- **[Crate names]** `mountaineer` and `mountaineer-testing` were free on crates.io on 2026-12-22, but names cannot be reserved without publishing. → Recheck before the first release.
- **[Baselines recorded on x86-64 Linux]** Other platforms may differ in annealing. → Quality tests keep running on Linux only; vectors run on every OS.

## Migration Plan

1. Move baselines and add vectors, with .NET tests using them. This is useful by itself and can be merged first.
2. Build the crates behind their own CI jobs, not yet part of the release.
3. Add the crates to the Release workflow in the pull request that sets the first shared version.

To roll back, remove `rust/` and its jobs; .NET does not depend on them.

## Open Questions

- Minimum supported Rust version: proposed 1.85, the first with the 2024 edition. Confirm when work starts.
- Should `mountaineer-testing` later offer a test attribute macro, matching the planned xUnit and NUnit adapters? Not needed for parity.
