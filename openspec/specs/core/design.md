# Mountaineer core design

_Draft, 18 December 2026._

The normative requirements are in [spec.md](spec.md). This document holds the design detail behind them: contracts, API sketches, layout and open questions.

## Overview

Mountaineer is a NuGet package for hill climbing and simulated annealing in .NET. It gives users a wide range of configuration while steering them towards memory-efficient data: problem definitions, search state and plug-in behaviour are all value types (`struct`s), so a search reads from the stack or inline memory instead of chasing heap references, and never boxes.

**Status:** spec only. Nothing here is built yet.

**Package:** `Mountaineer`, licensed `LGPL-3.0-only` (`PackageLicenseExpression` in `Directory.Build.props`).

**Related specs:**

- [Mountaineer.Testing](../testing/design.md): statistical runner, assertions and regression baselines.
- [Static abstract problem API](../../changes/add-static-problem-api/design.md): a later, instance-free way to define problems. Deferred, not part of v1; tracked as the OpenSpec change `add-static-problem-api`.

**Glossary**

- **Problem:** the user's definition of what is being optimised: how to score a state and how to produce a neighbour.
- **State:** one candidate solution, such as a vector of numbers or a tour of cities.
- **Neighbour:** a small change to a state, such as moving one value or swapping two cities.
- **Score:** the objective value of a state. The user chooses whether lower or higher is better.
- **Iteration:** one proposed move: build a neighbour, score it, accept or reject it.

## Design principles

| Principle | What it means in practice |
| --- | --- |
| Value types only | Problem, state, cooling schedule and observer must be `struct`s. This is enforced by generic constraints at compile time. |
| No delegates, boxing or virtual calls on the hot path | Behaviour is supplied through generic struct type parameters, so the JIT specialises and inlines each combination. |
| Zero allocation per iteration | After start-up, a search allocates 0 bytes, whatever its length. This is tested. |
| Missing capabilities fail at compile time | Variants that need extra problem features (such as enumerating every neighbour) only accept problems that implement the matching interface. No runtime `NotSupportedException`. |
| Copy little | The search keeps a fixed set of working states, created once at start-up and reused. Large states are copied only when a new best is found. |
| Repeatable | Every run is driven by a seedable struct RNG. Same seed, same result. |

## Problem contracts

```csharp
public interface IProblem<TState> where TState : struct
{
    // Score a state. Direction (minimise/maximise) is set in the options.
    double Evaluate(in TState state);

    // Write a random neighbour of `current` into `candidate`.
    void Neighbour(in TState current, ref TState candidate, ref Rng rng);

    // Copy one state into another. Lets states that own buffers deep-copy
    // into pre-allocated storage instead of allocating.
    void Copy(in TState source, ref TState destination);
}

// Needed by steepest-ascent hill climbing.
public interface IEnumerableNeighbourhood<TState> : IProblem<TState> where TState : struct
{
    int NeighbourCount(in TState current);
    void Neighbour(in TState current, int index, ref TState candidate);
}

// Needed by random-restart hill climbing.
public interface IRandomisable<TState> : IProblem<TState> where TState : struct
{
    void Randomise(ref TState state, ref Rng rng);
}
```

Problems are passed by `ref` with the constraint `where TProblem : struct, IProblem<TState>`, so a problem that holds data (such as a distance matrix) is never copied.

**State guidance.** Small fixed-size states should use inline storage (for example `[InlineArray]`) so the whole state lives inside the struct. Large or variable-size states may hold an array, allocated once by the user; `Copy` must then copy into the destination's existing buffer.

## Random numbers

`Rng` is a seedable `struct` (xoshiro256** or similar), always passed by `ref`. It provides `NextDouble`, `NextInt(max)` and `NextInt(min, max)`. `System.Random` is not used, because it is a class and its output is not guaranteed stable across .NET versions.

## Algorithms

### Hill climbing

| Variant | Behaviour | Extra problem requirement |
| --- | --- | --- |
| First-improvement | Accept the first random neighbour that is better. | None |
| Stochastic | Accept a random better neighbour with probability weighted by how much better it is. | None |
| Steepest-ascent | Evaluate every neighbour, move to the best one. | `IEnumerableNeighbourhood<TState>` |
| Random-restart | Run a hill climb repeatedly from randomised starts, keep the overall best. | `IRandomisable<TState>` |

### Simulated annealing

Accepts worse moves with probability `exp(-Δ / T)`, where `T` comes from a cooling schedule. The schedule is a struct type parameter.

```csharp
public interface ICoolingSchedule
{
    double InitialTemperature { get; }

    // Called once per batch of iterations. `acceptanceRate` is the share of
    // moves accepted in the batch just finished.
    double Next(double temperature, long iteration, double acceptanceRate);
}
```

Built-in schedules: `LinearCooling`, `GeometricCooling`, `LogarithmicCooling` and `AdaptiveCooling` (targets an acceptance rate). Users can write their own.

The schedule receives the acceptance rate over the last batch rather than whether the last move was accepted, so adaptive cooling works for any batch size.

## Configuration

| Area | Options |
| --- | --- |
| Direction | `Objective.Minimise` or `Objective.Maximise`. |
| Seed | Fixed seed, or a supplied `Rng`. |
| Stopping rules | Max iterations, time limit, target score, no-improvement limit, `CancellationToken`. Any combination; the first one met stops the run. |
| Cooling (annealing) | Any `ICoolingSchedule`, plus batch size for temperature updates. |
| Restarts (random-restart) | Number of restarts and the per-restart stopping rules. |
| Progress | Optional observer, see below. |

Options are `readonly struct`s built with `with` expressions or a small fluent builder that produces a struct.

## Progress observers

```csharp
public interface ISearchObserver<TState> where TState : struct
{
    void OnImproved(in TState best, double score, long iteration);
    void OnBatch(in SearchProgress progress); // iteration, temperature, acceptance rate, best score
}
```

Observers are structs passed by `ref`, so anything they count is visible to the caller after the run. `NullObserver` is the default and compiles away.

## Results

`SearchResult` is a `readonly struct` with: best score, iterations run, evaluations, elapsed time, stop reason, and (for random-restart) restarts completed. The best state is written into a `ref TState` supplied by the caller, so the result never copies or boxes it.

## API sketch

```csharp
var problem = new Rastrigin(dimensions: 8);
var best = default(RastriginState);

var options = AnnealingOptions.Create(new GeometricCooling(initial: 10.0, alpha: 0.995))
    with { Objective = Objective.Minimise, Seed = 42, Stop = Stop.After(iterations: 1_000_000) };

SearchResult result = SimulatedAnnealing.Run(ref problem, ref best, options);

var climb = HillClimbing.SteepestAscent(ref problem, ref best, new ClimbOptions { Seed = 42 });
```

## Performance targets

Measured with BenchmarkDotNet against a conventional implementation (delegates, class state, `System.Random`):

- 0 B allocated per run after start-up, for every algorithm and variant.
- Simulated annealing at least 2× faster than the conventional baseline on the same problem.

## Repository layout

| Project | Purpose |
| --- | --- |
| `src/Mountaineer` | The library. |
| `tests/Mountaineer.Tests` | Unit tests, including zero-allocation assertions. Randomised tests use fixed seeds. |
| `samples/` | Rastrigin (inline-array state) and travelling salesman (buffer state). |
| `benchmarks/` | BenchmarkDotNet suite, including the conventional baseline. Not shipped. |

Target frameworks: .NET 8 (LTS) and .NET 10.

## Alignment with Mountaineer.Testing

The Testing spec uses placeholder names (`IHillClimber`, `IProblem`). Once this API is agreed, the Testing spec should be updated so that:

- A trial wraps a struct-generic run (for example a factory returning `SearchResult`) instead of an `IHillClimber` instance.
- `RunRecord` fields map directly from `SearchResult` (score, iterations, evaluations, elapsed time).
- Minimise/maximise comes from the core `Objective` setting, which answers one of the Testing spec's open questions.

## Open questions

- [ ] Should problems be able to offer delta evaluation (score change for a move) to avoid full re-scoring?
- [ ] Is `double` enough for scores, or should the score type be generic (for example `int` for discrete problems)?
- [ ] Should multiple independent runs in parallel be part of the core, or left to Mountaineer.Testing and user code?
- [ ] Options as `with` expressions only, or also a fluent builder?
