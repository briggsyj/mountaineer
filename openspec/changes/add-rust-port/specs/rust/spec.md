# Spec Delta

## Purpose

The contract of the `mountaineer` and `mountaineer-testing` Rust crates: how the shared specs are expressed in Rust, and which .NET-specific requirements are replaced or omitted.

## ADDED Requirements

### Requirement: Exceptions to the shared specs

The Rust crates SHALL replace the `core` requirements "Value-type plug-ins", "Performance targets" and "Supported frameworks and licence" with the requirements in this spec. They SHALL omit the `static-problem-api` spec and the `testing` requirement "Optional test framework adapters", which exist for .NET only.

#### Scenario: Data-free problem
- **WHEN** a problem has no data of its own
- **THEN** the user defines it as a unit struct, which takes no space, and no separate static API is needed

### Requirement: Static dispatch only

Problems, cooling schedules and observers SHALL be supplied as generic type parameters bounded by traits. The public API SHALL NOT accept trait objects or closures for them, and the search loop SHALL NOT use dynamic dispatch.

#### Scenario: Trait object as a problem
- **WHEN** a user passes a `dyn` problem to an algorithm
- **THEN** the code fails to compile

### Requirement: Capability traits

Steepest ascent, random restart and incremental annealing SHALL each require the matching capability trait, so a missing capability is a compile error.

#### Scenario: Steepest ascent without an enumerable neighbourhood
- **WHEN** a user calls steepest ascent with a problem that does not implement the enumerable-neighbourhood trait
- **THEN** the code fails to compile

### Requirement: State ownership

A state SHALL be any sized type, including one that owns a buffer. The search SHALL create its working states once at start-up and reuse them, and SHALL copy a state only through the problem's copy operation, which writes into an existing state.

#### Scenario: State owning a vector
- **WHEN** a search runs on a state that owns a vector and finds a new best
- **THEN** the best is copied into the existing vector without allocating

### Requirement: Invalid options return errors

Invalid options SHALL be reported as an error value before the search begins, never as a panic. Where the type system can rule out an invalid value, it SHALL do so instead.

#### Scenario: Target score alone
- **WHEN** simulated annealing starts with only a target score as its stop rule
- **THEN** it returns an error naming the missing rule and evaluates nothing

#### Scenario: Negative batch size
- **WHEN** a user writes a negative batch size, sample count or restart count
- **THEN** the code fails to compile

### Requirement: No default schedule parameters

Built-in cooling schedules that need parameters SHALL NOT be constructible without them.

#### Scenario: Default geometric cooling
- **WHEN** a user tries to create geometric cooling through `Default`
- **THEN** the code fails to compile

### Requirement: Cancellation

A stop rule SHALL accept a shared cancellation flag that another thread can set. It SHALL count as a rule that ends the run on its own, and SHALL be checked at the same interval as in the `core` design.

#### Scenario: Flag set during a run
- **WHEN** the flag is set while a run is in progress
- **THEN** the run stops at its next check with cancellation as the stop reason

### Requirement: Safe and dependency-free core

The `mountaineer` crate SHALL contain no `unsafe` code and SHALL have no third-party runtime dependencies.

#### Scenario: Dependency tree
- **WHEN** a user adds only `mountaineer` to a project
- **THEN** no other third-party crate is added to its dependency tree

### Requirement: Rust performance

On each shared benchmark problem, simulated annealing in Rust SHALL be no slower than the .NET implementation run on the same machine with the same seed and iteration limit.

#### Scenario: Benchmark comparison
- **WHEN** both benchmark suites run simulated annealing on the same problem on one machine
- **THEN** Rust's median time is no higher than .NET's

### Requirement: Rust toolchain support

The crates SHALL declare a minimum supported Rust version and CI SHALL build and test with both that version and current stable. Raising the minimum SHALL be a minor version change at least.

#### Scenario: Newer language feature used by accident
- **WHEN** a change uses a feature newer than the declared minimum version
- **THEN** CI fails

### Requirement: Crate metadata

Each crate SHALL be licensed `LGPL-3.0-only WITH LGPL-3.0-linking-exception`, declare that SPDX expression, and include the licence and exception texts, a repository link and its own readme.

#### Scenario: Packaged crate
- **WHEN** a crate is packaged
- **THEN** the package contains a readme, the licence and exception texts, that licence expression and the shared version
