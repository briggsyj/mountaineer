# core Specification

## Purpose

The `Mountaineer` NuGet package provides hill climbing and simulated annealing for .NET. Problem definitions, search state and plug-in behaviour are value types, so a search never boxes and allocates nothing per iteration. Status: implemented in `src/Mountaineer`; the 2× performance target is not yet met (see design.md). Design detail, API sketches and open questions are in [design.md](design.md).

## Requirements

### Requirement: Value-type plug-ins

Problems, states, cooling schedules and observers SHALL be value types (`struct`s), enforced by generic constraints at compile time.

#### Scenario: Class used as a problem
- **WHEN** a user passes a reference type as the problem, state, cooling schedule or observer type argument
- **THEN** the code fails to compile

### Requirement: No indirection on the hot path

The search loop SHALL NOT use delegates, boxing or virtual calls. Behaviour SHALL be supplied through generic struct type parameters so the JIT can specialise and inline each combination.

#### Scenario: Struct problem in a run
- **WHEN** a search runs with a struct problem, cooling schedule and observer
- **THEN** no value is boxed and no delegate or virtual call is made per iteration

### Requirement: Zero allocation per iteration

After start-up, a search SHALL allocate 0 bytes, whatever its length, for every algorithm and variant. This SHALL be covered by tests.

#### Scenario: Long run
- **WHEN** any algorithm runs for 1,000,000 iterations after start-up
- **THEN** the bytes allocated during those iterations are 0

### Requirement: Compile-time capability checks

Variants that need extra problem features SHALL accept only problems that implement the matching interface. Missing capabilities SHALL fail at compile time, never with a runtime `NotSupportedException`.

#### Scenario: Steepest ascent without an enumerable neighbourhood
- **WHEN** a user calls steepest-ascent hill climbing with a problem that does not implement `IEnumerableNeighbourhood<TState>`
- **THEN** the code fails to compile

#### Scenario: Random restart without randomisation
- **WHEN** a user calls random-restart hill climbing with a problem that does not implement `IRandomisable<TState>`
- **THEN** the code fails to compile

### Requirement: Minimal copying

The search SHALL keep a fixed set of working states, created once at start-up and reused. Problems SHALL be passed by `ref` so problem data is never copied. Large states SHALL be copied only when a new best is found, through the problem's `Copy` member.

#### Scenario: Problem holding a distance matrix
- **WHEN** a search runs on a problem that holds a large data structure
- **THEN** the problem is passed by reference and its data is not copied

#### Scenario: Buffer-backed state
- **WHEN** a new best state is found and the state owns a buffer
- **THEN** the state is copied into the existing destination buffer via `Copy`, without allocating

### Requirement: Repeatable runs

Every run SHALL be driven by a seedable struct RNG passed by `ref`. The library SHALL NOT use `System.Random`.

#### Scenario: Same seed twice
- **WHEN** the same algorithm, problem, options and seed are run twice
- **THEN** both runs produce the same best score, best state and iteration count

### Requirement: Problem contract

A problem SHALL implement `IProblem<TState>`: evaluate a state, write a random neighbour into a candidate, and copy one state into another. Steepest ascent SHALL additionally require `IEnumerableNeighbourhood<TState>`, and random restart `IRandomisable<TState>`.

#### Scenario: Minimal problem
- **WHEN** a user implements only `IProblem<TState>`
- **THEN** first-improvement and stochastic hill climbing and simulated annealing accept it

### Requirement: Hill-climbing variants

The library SHALL provide first-improvement, stochastic, steepest-ascent and random-restart hill climbing.

#### Scenario: First improvement
- **WHEN** first-improvement hill climbing proposes a neighbour that is better than the current state
- **THEN** it moves to that neighbour

#### Scenario: Steepest ascent
- **WHEN** steepest-ascent hill climbing runs an iteration
- **THEN** it evaluates every neighbour and moves to the best one

#### Scenario: Random restart
- **WHEN** random-restart hill climbing finishes
- **THEN** it returns the best result across all randomised restarts

### Requirement: Simulated annealing

Simulated annealing SHALL accept a worse move with probability `exp(-Δ / T)`, where `T` comes from a cooling schedule supplied as a struct type parameter.

#### Scenario: Worse move at high temperature
- **WHEN** a candidate is worse than the current state by Δ at temperature T
- **THEN** it is accepted with probability `exp(-Δ / T)`

### Requirement: Cooling schedules

Cooling schedules SHALL implement `ICoolingSchedule` and SHALL be updated once per batch of iterations with the acceptance rate over that batch. The library SHALL ship linear, geometric, logarithmic and adaptive schedules, and users SHALL be able to write their own.

#### Scenario: Adaptive cooling with a large batch
- **WHEN** adaptive cooling runs with any batch size
- **THEN** it receives the share of moves accepted in the batch just finished and adjusts the temperature towards its target rate

### Requirement: Configuration

Options SHALL be `readonly struct`s covering objective direction (minimise or maximise), seed or supplied RNG, stopping rules, cooling and batch size, restarts, and an optional observer.

#### Scenario: Maximising
- **WHEN** the options set `Objective.Maximise`
- **THEN** higher scores are treated as better throughout the search

### Requirement: Stopping rules

A run SHALL support max iterations, time limit, target score, no-improvement limit and `CancellationToken`, in any combination. The first rule met SHALL stop the run and be reported as the stop reason.

#### Scenario: Two rules combined
- **WHEN** a run is configured with an iteration limit and a target score, and the target is reached first
- **THEN** the run stops and its stop reason is the target score

### Requirement: Progress observers

Observers SHALL be structs implementing `ISearchObserver<TState>`, passed by `ref`, and notified on each improvement and each batch. The default `NullObserver` SHALL add no cost.

#### Scenario: Counting improvements
- **WHEN** a struct observer counts `OnImproved` calls during a run
- **THEN** the caller sees the final count in its observer variable after the run

### Requirement: Search results

A run SHALL return a `readonly struct` `SearchResult` with best score, iterations, evaluations, elapsed time, stop reason, and restarts completed for random restart. The best state SHALL be written into a caller-supplied `ref TState`.

#### Scenario: Reading the best state
- **WHEN** a run finishes
- **THEN** the best state is in the caller's `ref` variable and the result struct holds no copy of it

### Requirement: Performance targets

Measured with BenchmarkDotNet against a conventional implementation (delegates, class state, `System.Random`), simulated annealing SHALL be at least 2× faster on the same problem.

#### Scenario: Benchmark comparison
- **WHEN** the benchmark suite runs simulated annealing and the conventional baseline on the same problem
- **THEN** Mountaineer is at least twice as fast

### Requirement: Supported frameworks and licence

The package SHALL target .NET 8 (LTS) and .NET 10 and SHALL be licensed `LGPL-3.0-only`.

#### Scenario: Package metadata
- **WHEN** the package is built
- **THEN** it contains `net8.0` and `net10.0` assets and declares `LGPL-3.0-only` as its licence expression
