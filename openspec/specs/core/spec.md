# core Specification

## Purpose

The `Mountaineer` NuGet package provides hill climbing and simulated annealing for .NET. Problem definitions, search state and plug-in behaviour are value types, so a search never boxes and allocates nothing per iteration. Status: implemented in `dotnet/src/Mountaineer`; the 2× performance target is not yet met (see design.md). Design detail, API sketches and open questions are in [design.md](design.md).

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

A problem SHALL implement `IProblem<TState>`: evaluate a state, write a random neighbour into a candidate, and copy one state into another. Steepest ascent SHALL additionally require `IEnumerableNeighbourhood<TState>`, random restart `IRandomisable<TState>`, and incremental annealing `IIncrementalProblem<TState>`.

#### Scenario: Minimal problem
- **WHEN** a user implements only `IProblem<TState>`
- **THEN** first-improvement and stochastic hill climbing and simulated annealing accept it

#### Scenario: Incremental annealing without delta evaluation
- **WHEN** a user calls `SimulatedAnnealing.RunIncremental` with a problem that does not implement `IIncrementalProblem<TState>`
- **THEN** the code fails to compile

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

Simulated annealing SHALL accept a worse move with probability `exp(-Δ / T)`, where `T` starts at the initial temperature and is updated by a cooling schedule supplied as a struct type parameter. The schedule SHALL be an optional argument: when it is omitted, the run SHALL use geometric cooling from the initial temperature to 1/1000 of it over the iteration limit, or a factor of 0.995 per batch when there is no iteration limit.

#### Scenario: Worse move at high temperature
- **WHEN** a candidate is worse than the current state by Δ at temperature T
- **THEN** it is accepted with probability `exp(-Δ / T)`

#### Scenario: No schedule given
- **WHEN** a user runs simulated annealing with options that set only a seed and an iteration limit
- **THEN** the run cools geometrically and ends at 1/1000 of its initial temperature

### Requirement: Cooling schedules

Cooling schedules SHALL implement `ICoolingSchedule` and SHALL be updated once per batch with a `CoolingStep` (temperature, initial temperature, iteration, batch acceptance rate). Schedules SHALL be scale-free, with parameters relative to the initial temperature. The library SHALL ship linear, geometric, logarithmic and adaptive schedules; users SHALL be able to write their own. A default-constructed built-in schedule SHALL throw.

#### Scenario: Adaptive cooling with a large batch
- **WHEN** adaptive cooling runs with any batch size
- **THEN** it receives the share of moves accepted in the batch just finished and adjusts the temperature towards its target rate

#### Scenario: Same schedule at different score scales
- **WHEN** the same schedule is used on two problems whose scores differ by a factor of 1,000
- **THEN** the temperature relative to each run's initial temperature follows the same path

#### Scenario: Default-constructed schedule
- **WHEN** a run uses `default(GeometricCooling)`
- **THEN** it throws `InvalidOperationException` instead of silently becoming a greedy climb

### Requirement: Configuration

Options SHALL be non-generic `readonly struct`s covering objective direction (minimise or maximise), seed or supplied RNG, stopping rules, batch size, restarts, and for annealing the initial temperature and initial acceptance rate. Cooling schedules and observers SHALL be passed as arguments, not options. Numeric options left at 0 SHALL use their documented default, and negative values SHALL throw `ArgumentOutOfRangeException`.

#### Scenario: Maximising
- **WHEN** the options set `Objective.Maximise`
- **THEN** higher scores are treated as better throughout the search

#### Scenario: Negative batch size
- **WHEN** a run is started with a negative batch size, sample count or restart count
- **THEN** it throws `ArgumentOutOfRangeException`

### Requirement: Stopping rules

A run SHALL support max iterations, time limit, target score, no-improvement limit and `CancellationToken`, in any combination. The first rule met SHALL stop the run and be reported as the stop reason. Variants that need stopping rules SHALL require at least one rule that ends the run on its own (iterations, time, no-improvement or a cancellable token); a target score alone SHALL be rejected, because it may never be reached.

#### Scenario: Two rules combined
- **WHEN** a run is configured with an iteration limit and a target score, and the target is reached first
- **THEN** the run stops and its stop reason is the target score

#### Scenario: Target score alone
- **WHEN** simulated annealing or first-improvement hill climbing is started with only a target score
- **THEN** it throws `ArgumentException` before the search begins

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

### Requirement: Estimated initial temperature

When the initial temperature is left at 0, simulated annealing SHALL estimate it before the run from a sample of `BatchSize` moves from the starting state, so that the mean worsening move is accepted with the initial acceptance probability (default 0.8). The sample SHALL use the run's RNG, SHALL allocate nothing, and its evaluations SHALL be counted as evaluations but not iterations.

#### Scenario: Uniform worsening moves
- **WHEN** every move is worse by exactly 1 and the initial acceptance is 0.5
- **THEN** the initial temperature is `-1 / ln 0.5` and about half the moves in the first batch are accepted

#### Scenario: Repeatable estimate
- **WHEN** the same run is repeated with the same seed
- **THEN** both runs estimate the same initial temperature and produce the same result

### Requirement: Delta evaluation

The library SHALL provide `IIncrementalProblem<TState>`, whose `ProposeMove` returns the score change of a random move without applying it and whose `ApplyMove` applies the last proposed move, and `SimulatedAnnealing.RunIncremental`, which applies a move only when it is accepted. The run SHALL keep one working state and SHALL allocate nothing per iteration.

#### Scenario: Exact deltas
- **WHEN** a problem's deltas are exact and the same options and seed are used with `Run` and `RunIncremental`
- **THEN** both runs report the same best score, iterations and best state

#### Scenario: Allocation in an incremental run
- **WHEN** incremental annealing runs for 1,000,000 iterations after start-up
- **THEN** the bytes allocated during those iterations are 0

### Requirement: Exact incremental best score

Incremental annealing SHALL re-score the current state with `Evaluate` once per batch and before accepting a new best, so the reported best score is always an exact evaluation of the best state.

#### Scenario: Rounding drift
- **WHEN** deltas are summed with floating-point rounding over a long run
- **THEN** the reported best score equals `Evaluate` of the returned best state
