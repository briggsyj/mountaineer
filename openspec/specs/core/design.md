# Mountaineer core design

_18 December 2026. Implemented; see Implementation decisions._

The normative requirements are in [spec.md](spec.md). This document holds the design detail behind them: contracts, API sketches, layout and open questions.

## Overview

Mountaineer is a NuGet package for hill climbing and simulated annealing in .NET. It gives users a wide range of configuration while steering them towards memory-efficient data: problem definitions, search state and plug-in behaviour are all value types (`struct`s), so a search reads from the stack or inline memory instead of chasing heap references, and never boxes.

**Status:** implemented in `dotnet/src/Mountaineer` (v0.1.0, not yet published). Decisions taken during implementation are listed under [Implementation decisions](#implementation-decisions).

**Package:** `Mountaineer`, licensed `LGPL-3.0-only` (`PackageLicenseExpression` in `dotnet/Directory.Build.props`).

**Related specs:**

- [Mountaineer.Testing](../testing/design.md): statistical runner, assertions and regression baselines.
- [Static abstract problem API](../static-problem-api/design.md): an optional, instance-free way to define data-free problems. Implemented through the archived OpenSpec change `add-static-problem-api`.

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

var options = new AnnealingOptions { Seed = 42, Stop = Stop.After(iterations: 1_000_000) };

// Default schedule and an estimated start temperature.
SearchResult result = SimulatedAnnealing.Run(ref problem, ref best, options);

// Or choose both.
result = SimulatedAnnealing.Run(ref problem, ref best, new GeometricCooling(alpha: 0.995), options with { InitialTemperature = 10 });

// Delta evaluation, for problems that implement IIncrementalProblem<TState>.
result = SimulatedAnnealing.RunIncremental(ref problem, ref best, options);

var climb = HillClimbing.SteepestAscent(ref problem, ref best, new ClimbOptions { Seed = 42 });
```

## Performance targets

Measured with BenchmarkDotNet against a conventional implementation (delegates, class state, `System.Random`):

- 0 B allocated per run after start-up, for every algorithm and variant.
- Simulated annealing at least 2× faster than the conventional baseline on the same problem.

## Repository layout

| Project | Purpose |
| --- | --- |
| `dotnet/src/Mountaineer` | The library. |
| `dotnet/tests/Mountaineer.Tests` | Unit tests, including zero-allocation assertions. Randomised tests use fixed seeds. |
| `dotnet/samples/` | Rastrigin (inline-array state) and travelling salesman (buffer state). |
| `dotnet/benchmarks/` | BenchmarkDotNet suite, including the conventional baseline. Not shipped. |

Target frameworks: .NET 8 (LTS) and .NET 10.

## Alignment with Mountaineer.Testing

The Testing spec uses placeholder names (`IHillClimber`, `IProblem`). Once this API is agreed, the Testing spec should be updated so that:

- A trial wraps a struct-generic run (for example a factory returning `SearchResult`) instead of an `IHillClimber` instance.
- `RunRecord` fields map directly from `SearchResult` (score, iterations, evaluations, elapsed time).
- Minimise/maximise comes from the core `Objective` setting, which answers one of the Testing spec's open questions.

## Open questions

Resolved with a default during implementation (December 2026). Each can be revisited through an OpenSpec change.

- [x] Should problems be able to offer delta evaluation (score change for a move) to avoid full re-scoring? **Yes, for annealing** (change `improve-api-usability`): `IIncrementalProblem<TState>` and `SimulatedAnnealing.RunIncremental`. Hill-climbing variants are an open follow-up.
- [x] Should the library offer a delegate-based quick-start façade? **No** (John, December 2026): efficiency is the point, so the struct API is made more accessible instead (default schedule, estimated start temperature, non-generic options).
- [x] Is `double` enough for scores, or should the score type be generic? **`double` for v1.** A generic score type would add a type parameter to every call and every observer for little gain; integer scores fit exactly in a `double` up to 2^53.
- [x] Should multiple independent runs in parallel be part of the core? **No.** The core runs one search on the calling thread. Mountaineer.Testing runs trials in parallel, and users can do the same with `Parallel.For`, because each run owns its RNG and working states.
- [x] Options as `with` expressions only, or also a fluent builder? **`with` expressions only**, plus small fluent helpers on `Stop` (`Stop.After(...).OrAtScore(...)`). A separate builder would duplicate every property.

## Implementation decisions

Choices the spec left open, taken while building v0.1.0:

| Area | Decision |
| --- | --- |
| `Copy` contract | If the destination has no buffer yet (`default`), `Copy` allocates one. Algorithms create their working states this way, once, at start-up; the interfaces stay exactly as sketched above. |
| Working states | First-improvement and annealing keep two working states; stochastic and steepest ascent keep three. Moves swap `ref` locals rather than copying. |
| Best-state copies | Annealing saves the best lazily: it copies into the caller's state only when it is about to move away from a best that has not been saved yet, plus once at the end. That is at most one copy per new best and usually far fewer. Hill climbing never moves to a worse state, so it copies the final state into the caller's once, at the end. Annealing also hoists `1/T` out of the acceptance test. |
| Observer | Passed as a `ref` argument rather than inside the options, because only a `ref` argument lets the caller see what a struct observer recorded. The no-op observer is `NullObserver<TState>`, since `ISearchObserver<TState>` is generic. |
| Overloads | Each hill-climbing algorithm has three overloads: seeded from the options; with an observer; with an observer and a caller-supplied `ref Rng` (which overrides `Seed`). Annealing (`Run` and `RunIncremental`) has five: the same three with a cooling schedule argument, plus two without one that use the default schedule. |
| Option defaults | Options are `readonly record struct`s. Numeric options left at 0 mean their documented default (batch size 1,000 for climbing and 100 for annealing, 8 stochastic samples, 10 restarts), so `default(ClimbOptions)` is valid. |
| Stopping rules | At least one rule is required, except for steepest ascent (which also stops at a local optimum). Time limit and cancellation are checked every 256 *evaluations*, including inside a stochastic sample or a steepest-ascent neighbourhood scan, so a wide neighbourhood cannot overshoot the limit. An interrupted iteration is abandoned and the current state stands. `Stop` validates its values whichever way it is built (factory, fluent or `with`). Two extra stop reasons: `LocalOptimum` and `RestartsCompleted`. |
| Stochastic hill climbing | Each iteration samples `StochasticSamples` random neighbours (default 8) and moves to one of the better ones, chosen with probability proportional to its improvement (weighted reservoir sampling). |
| Random restart | `RandomRestart` uses first-improvement climbs and needs per-restart rules (`RestartStop`). `RandomRestartSteepestAscent` (needs both capabilities) ends each climb at a local optimum. `Stop` applies to the whole run; `RestartStop` to each climb. The caller's state is only a template for working storage; every climb starts from `Randomise`. |
| Cooling schedules | Scale-free: each receives a `CoolingStep` (temperature, initial temperature, iteration, batch acceptance rate). `LinearCooling(decrement, minimum)` (shares of T0), `GeometricCooling(alpha)` and `GeometricCooling.Over(iterations, batchSize, finalRatio)`, `LogarithmicCooling(rate)`: `T = T0 / (1 + rate·ln(1 + iteration))`, and `AdaptiveCooling(targetAcceptance, gain, targetDecay, minimum, maximum)`: `T ← T·exp(gain·(target − rate))`, clamped to [minimum·T0, maximum·T0], with an optional decaying target so the search still settles. Default when no schedule is passed: `GeometricCooling.Over` the iteration limit (to T0/1000), else `GeometricCooling(0.995)`. |
| Initial temperature | `AnnealingOptions.InitialTemperature`; 0 estimates it before the run from `BatchSize` sampled moves as `−mean(Δ⁺) / ln(InitialAcceptance)` (default acceptance 0.8). The sample uses the run's RNG; its evaluations count as evaluations, not iterations. |
| Incremental annealing | One working state. The move is held by the problem between `ProposeMove` and `ApplyMove`, because a `TMove` type argument could not be inferred. The current state is re-scored once per batch and before any new best is accepted, so the reported best is exact; the best is then copied eagerly. |
| RNG | xoshiro256** seeded through SplitMix64. `default(Rng)` is rejected at run start; the test suite pins the output for seed 42. |
| NaN scores | A NaN from `Evaluate` ranks as the worst possible score in every algorithm, so a run never moves to or reports a NaN while a finite score is available. |
| Result objective | `SearchResult` carries the `Objective` the run used, so tools reading results (Mountaineer.Testing) rank scores the same way. |
| Annealing validation | `InitialTemperature` must be 0 or positive and finite, and `InitialAcceptance` 0 or in (0, 1). A default-constructed built-in schedule throws `InvalidOperationException` at its first update (once per batch). `AdaptiveCooling` has an explicit parameterless constructor, because `new AdaptiveCooling()` would otherwise bind to the all-zero struct default. |
| Option validation | Stopping rules must include one that ends the run on its own (iterations, time, no-improvement or a cancellable token); a target score alone throws. Negative `BatchSize`, `StochasticSamples` and `Restarts` throw; 0 means the default. |
| Determinism across platforms | Repeatability is promised for the same seed, OS and runtime. Scores use `double` maths from the runtime's libm (`Math.Exp`, `Math.Cos`), which can differ in the last bit between platforms, so trajectories may diverge across OSes. Not yet measured in CI. |

### Performance target: not yet met

The zero-allocation target is met and tested for every algorithm. The 2× speed target is **not** met. BenchmarkDotNet (`dotnet/benchmarks/Mountaineer.Benchmarks`, .NET 10, 4-core Linux container, 200,000 iterations) measured Mountaineer against a conventional annealer (delegates, class state, `System.Random`):

| Problem | Conventional | Mountaineer | Speed-up |
| --- | --- | --- | --- |
| Rastrigin, 8-D | 33.4 ms, 4.8 KB | 38.6 ms, 0 B | none (within noise) |
| Sphere, 8-D | 10.4 ms, 12 KB | 8.3 ms, 0 B | 1.25× |
| 1-D quadratic | 6.6 ms, 0.9 KB | 5.3 ms, 0 B | 1.23× |

On these problems most of the time goes on work both versions share (the objective's `Math.Cos` calls, `Math.Exp` in the acceptance test, random numbers), and .NET's delegate calls are cheap. Reaching 2× needs either a heavier baseline workload or further tuning (for example skipping `Math.Exp` when the acceptance probability is negligible). The requirement stays in the spec until it is met or revised.
