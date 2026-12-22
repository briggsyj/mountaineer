# Proposal

## Why

Mountaineer's design (static dispatch, no allocation per iteration, capabilities checked at compile time) maps naturally onto Rust, and a Rust implementation would bring it to users outside .NET. The two implementations are only worth having under one name if they behave the same, so the contract between them needs to be agreed before any Rust is written.

John decided (2026-12-22) that the repository becomes a monorepo, that every language is released in lockstep, and that the Rust port is held to the same specs and quality baselines as .NET.

## What Changes

- New crate `mountaineer`: the same hill-climbing and simulated-annealing algorithms, cooling schedules, stop rules, observers and random number generator as the .NET package, through generic traits.
- New crate `mountaineer-testing`: the same trial runner, confidence-bound assertions and baselines, reading and writing the same baseline files.
- New shared folder `conformance/`: the quality baselines (moved from `dotnet/tests/Mountaineer.QualityTests/baselines/`) and golden run vectors that both languages test against.
- CI gains Rust jobs, and the Release workflow packs the crates into the same release as the NuGet packages.
- No change to the .NET public API or behaviour. Not breaking.

## Capabilities

### New Capabilities

- `rust`: the Rust crates' contract, including where Rust idiom replaces a .NET-specific requirement.
- `language-parity`: what must be identical across implementations, how that is tested, and lockstep releases.

### Modified Capabilities

None. `core` and `testing` stay as they are and also apply to Rust, except where `rust` says otherwise.

## Impact

- **Code:** new `rust/` workspace and `conformance/` folder. The .NET quality tests read baselines from the new folder.
- **CI and releases:** new jobs in `ci.yml` and `release.yml`. A Rust failure blocks a .NET release, and the other way round, which is the point of lockstep.
- **Maintenance:** a change to algorithm behaviour has to land in both languages in one pull request.
- **Licence:** `LGPL-3.0-only` puts extra duties on closed-source applications that link statically, which is how Rust crates are used. This must be settled before the crates are published (see design.md, Risks).
