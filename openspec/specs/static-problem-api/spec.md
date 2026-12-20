# static-problem-api Specification

## Purpose

An optional, instance-free way to define Mountaineer problems as types with C# static abstract interface members, for problems that carry no data of their own.

## Requirements

### Requirement: Static problem contracts

The library SHALL provide `IStaticProblem<TState>`, `IStaticEnumerableNeighbourhood<TState>` and `IStaticRandomisable<TState>`, mirroring the instance contracts with static abstract members.

#### Scenario: Data-free problem as a type
- **WHEN** a user defines Rastrigin as a struct implementing `IStaticProblem<RastriginState>`
- **THEN** they can run an algorithm on it without constructing or passing a problem instance

### Requirement: One algorithm for both APIs

Every algorithm SHALL accept static problems through a zero-size adapter that implements `IProblem<TState>` by forwarding to the static members, so no algorithm is written twice. Static annealing overloads SHALL take the same optional cooling schedule argument and defaults as the instance API.

#### Scenario: Same result from both APIs
- **WHEN** the same problem logic is run once through the static API and once through the instance API with the same options and seed
- **THEN** both runs produce the same result

#### Scenario: Static annealing without a schedule
- **WHEN** a user calls `SimulatedAnnealing.Run<TProblem, TState>(ref state, options)` on a static problem
- **THEN** it runs with the default schedule and an estimated initial temperature

### Requirement: Core guarantees preserved

Static problems SHALL keep the core guarantees: value types only, zero allocation per iteration, and compile-time capability checks, on .NET 8 and .NET 10.

#### Scenario: Steepest ascent with a static problem lacking neighbourhood enumeration
- **WHEN** a user calls steepest-ascent hill climbing with a static problem that does not implement `IStaticEnumerableNeighbourhood<TState>`
- **THEN** the code fails to compile

#### Scenario: Allocation in a static run
- **WHEN** an algorithm runs on a static problem for 1,000,000 iterations after start-up
- **THEN** the bytes allocated during those iterations are 0

### Requirement: Instance API remains primary

The instance-based `IProblem<TState>` SHALL remain the primary, fully supported API. Problems that carry data SHALL be directed to it, because static fields make concurrent runs with different data unsafe.

#### Scenario: Problem with a distance matrix
- **WHEN** a problem needs per-instance data such as a distance matrix
- **THEN** the documentation directs the user to the instance API
