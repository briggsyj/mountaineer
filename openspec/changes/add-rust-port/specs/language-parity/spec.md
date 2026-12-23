# Spec Delta

## Purpose

Defines what must be identical across Mountaineer's language implementations, how that is proven in CI, and how they are released together.

## ADDED Requirements

### Requirement: Shared behaviour specs

Every language implementation SHALL meet the `core` and `testing` specs. A language's own spec SHALL list each requirement it replaces or omits because the requirement is specific to another language; any requirement not listed applies in full.

#### Scenario: Requirement not listed as an exception
- **WHEN** a `core` requirement is not named as replaced or omitted in the `rust` spec
- **THEN** the Rust implementation meets it as written and has a test for each of its scenarios

### Requirement: Identical random streams

The random number generator SHALL produce the same sequence in every language for the same seed, for raw 64-bit values, doubles in [0, 1) and bounded integers.

#### Scenario: Same seed in two languages
- **WHEN** generators in two languages are created with seed 42 and asked for the same draws in the same order
- **THEN** every value is bit-identical

### Requirement: Identical runs on exact arithmetic

For the same seed, options and problem logic, implementations SHALL draw random numbers in the same order and return the same best score, best state, iterations, evaluations and stop reason, when the run stops by a rule other than time or cancellation and depends only on correctly rounded arithmetic (add, subtract, multiply, divide).

#### Scenario: Hill climbing on an integer-valued problem
- **WHEN** any hill-climbing variant runs in two languages with the same seed and options on a problem with integer scores
- **THEN** both return the same best score, best state, iterations, evaluations and stop reason

### Requirement: Equivalent annealing quality

Simulated annealing uses exponentials and logarithms whose last bit may differ between maths libraries, so bit-identical annealing runs SHALL NOT be promised across languages. Annealing SHALL instead meet the same quality baselines, within the tolerances recorded in them.

#### Scenario: One acceptance test rounds differently
- **WHEN** two languages compute an acceptance probability that differs in the last bit and their runs diverge
- **THEN** no parity requirement is broken, provided both still meet the annealing baselines

### Requirement: Golden run vectors

The repository SHALL hold one shared set of golden vectors: seed, options and expected result for the random number generator and every hill-climbing variant, for both objectives. Every implementation SHALL test against that set in CI.

#### Scenario: Draw order changes in one language
- **WHEN** a change makes one implementation draw random numbers in a different order
- **THEN** that implementation's conformance tests fail until the vectors and every implementation are updated in the same pull request

### Requirement: One set of quality baselines

There SHALL be one committed baseline file per quality test, used by every language. A language SHALL NOT have its own copy or its own tolerance.

#### Scenario: Port is worse than the baseline
- **WHEN** a Rust quality test's result is worse than the shared baseline by more than its tolerance
- **THEN** the test fails, as it would for .NET

#### Scenario: Baseline is rewritten
- **WHEN** a pull request rewrites a shared baseline
- **THEN** CI compares every language against the new file

### Requirement: Portable baseline files

Every language's testing package SHALL read and write the same baseline schema and compute the same config hash for the same trial settings. Time-based metrics SHALL be skipped when the baseline was recorded by another language.

#### Scenario: Baseline recorded by .NET, checked by Rust
- **WHEN** a trial with the same runs, seeds, stop rule and objective is checked in Rust against a file written by .NET
- **THEN** the config hashes match and the metrics are compared

### Requirement: Lockstep releases

All languages' packages SHALL share one version, taken from one file, and SHALL be released together under one tag. A release SHALL NOT start unless every language's checks pass.

#### Scenario: One language fails
- **WHEN** the Rust checks fail on `main` and the .NET checks pass
- **THEN** no package is released for either language

#### Scenario: Package version drifts
- **WHEN** a package manifest declares a version other than the shared one
- **THEN** CI fails
