# Tasks

## 1. Shared conformance data

- [ ] 1.1 Move the quality baselines to `conformance/baselines/` and point the .NET quality tests at them; verify all seven quality tests pass without rewriting a file
- [ ] 1.2 Document the canonical config-hash text in the `testing` design and add hash vectors, including very large and very small scores; verify a .NET test reproduces every vector
- [ ] 1.3 Generate golden vectors for the random number generator and every hill-climbing variant, both objectives, into `conformance/vectors/`; verify a .NET test reproduces them on Linux, Windows and macOS

## 2. Workspace and CI

- [ ] 2.1 Create the `rust/` workspace with both crates, lints, `forbid(unsafe_code)` and `deny(missing_docs)`; verify `cargo build`, `cargo fmt --check` and `cargo clippy -- -D warnings` pass
- [ ] 2.2 Add Rust jobs to `ci.yml` (three operating systems on stable, plus the minimum version on Linux) and to `ci-passed`; verify a deliberately failing Rust test fails `CI passed`
- [ ] 2.3 Extend the version check to compare the workspace manifest with `VERSION`; verify a mismatch fails CI
- [ ] 2.4 Add Cargo to Dependabot, Rust to CodeQL and `rust/target/` to `.gitignore`; verify the CodeQL job passes
- [ ] 2.5 Add Rust layout, commands, design and comment rules to `AGENTS.md`, and allow the testing crate's dependencies there; verify each documented command runs as written

## 3. Core crate

- [ ] 3.1 Implement `Rng`; verify it reproduces the shared vectors
- [ ] 3.2 Implement the problem and capability traits, options, stop rules, cancellation, results and observers; verify tests cover each scenario in the stopping-rule, configuration and observer requirements
- [ ] 3.3 Implement the hill-climbing variants; verify every golden vector passes on all three operating systems
- [ ] 3.4 Implement cooling schedules, the estimated initial temperature and simulated annealing; verify tests cover each scenario in those requirements
- [ ] 3.5 Implement incremental annealing; verify it matches full evaluation when deltas are exact
- [ ] 3.6 Add zero-allocation tests for every algorithm; verify each allocates 0 bytes over 1,000,000 iterations
- [ ] 3.7 Add compile-fail tests for trait objects, each missing capability, negative counts and `Default` schedules; verify they fail to compile for the expected reason
- [ ] 3.8 Write API docs and the crate readme with a runnable example; verify `cargo test --doc` passes

## 4. Testing crate

- [ ] 4.1 Implement the trial runner, seed sources and metrics; verify results are identical with one thread and with many
- [ ] 4.2 Implement Wilson and bootstrap intervals, assertions and the sample-size check; verify the spec's worked examples (91 of 100 runs; 73 runs needed)
- [ ] 4.3 Implement baselines, updates, reports and the config hash; verify the hash vectors pass and a file written by either language is accepted by the other
- [ ] 4.4 Write API docs and the crate readme; verify `cargo test --doc` passes

## 5. Quality, samples and benchmarks

- [ ] 5.1 Port the quality tests against `conformance/baselines/`; verify all seven pass with no baseline rewritten
- [ ] 5.2 Port the Rastrigin and travelling-salesman samples; verify both run in CI
- [ ] 5.3 Add a benchmark suite with the .NET suite's problems; verify the "Rust performance" requirement on one machine and record the numbers in `design.md`

## 6. Release

- [ ] 6.1 Declare `LGPL-3.0-only WITH LGPL-3.0-linking-exception` in the manifests, ship the licence and exception texts with each crate, and explain the difference from .NET in the readmes and `CONTRIBUTING.md`; verify the packaged crates contain them
- [ ] 6.2 Pack the crates in the Release workflow, handle pre-release suffixes and attach the `.crate` files; verify with a dry run on a branch
- [ ] 6.3 Add opt-in crates.io trusted publishing and document it in `docs/releasing.md`; verify the job is skipped while its variable is unset
- [ ] 6.4 Make the root `README.md` and the documentation site (`docs/`) cover both languages, with .NET and Rust guides; verify every link resolves

## Workflow follow-up

- Archive this change once it is implemented, so `rust` and `language-parity` join `openspec/specs`.
