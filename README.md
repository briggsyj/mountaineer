# Mountaineer

A hill-climbing optimisation library for .NET.

> **Status:** v0.1.0, built from the specs in [`openspec/`](openspec). Not yet published to NuGet.

Mountaineer is hill climbing and simulated annealing for .NET, built so a search never boxes and allocates nothing per iteration. Problems, states, cooling schedules and observers are all `struct`s, supplied through generic type parameters, so the JIT specialises and inlines each combination.

## Packages

| Package | Purpose |
| --- | --- |
| `Mountaineer` | First-improvement, stochastic, steepest-ascent and random-restart hill climbing, and simulated annealing with linear, geometric, logarithmic and adaptive cooling. See the [spec](openspec/specs/core/spec.md). |
| `Mountaineer.Testing` | Statistical test runner, confidence-bound quality assertions and regression baselines for stochastic optimisers. See the [spec](openspec/specs/testing/spec.md). |

Both target .NET 8 and .NET 10. Optional xUnit and NUnit adapters for `Mountaineer.Testing` are specified but not built yet.

## Quick start

Define a problem as a struct, then run an algorithm on it. The problem and state are passed by `ref`: the problem's data is never copied, and the best state comes back in the state variable.

```csharp
using Mountaineer;

public struct Distance : IProblem<int>
{
    public double Evaluate(in int x) => Math.Abs(x - 137);
    public void Neighbour(in int current, ref int candidate, ref Rng rng) => candidate = current + rng.NextInt(-3, 4);
    public void Copy(in int source, ref int destination) => destination = source;
}

var problem = new Distance();
var best = 0;

var result = SimulatedAnnealing.Run(ref problem, ref best, new AnnealingOptions
{
    Seed = 42,
    Stop = Stop.After(iterations: 100_000, targetScore: 0),
});
// best == 137, result.StopReason == StopReason.TargetScore
```

There is no temperature to tune. The starting temperature is estimated from a sample of moves (so that about 80% of worsening moves are accepted at first), and the default schedule cools geometrically over the iteration budget. To choose them yourself, pass a schedule and set `InitialTemperature`:

```csharp
var options = new AnnealingOptions { Seed = 42, InitialTemperature = 10, Stop = Stop.After(iterations: 100_000) };
SimulatedAnnealing.Run(ref problem, ref best, new AdaptiveCooling(targetAcceptance: 0.3), options);
```

Schedules (`GeometricCooling`, `LinearCooling`, `LogarithmicCooling`, `AdaptiveCooling`) describe the shape of the cooling relative to the starting temperature, so the same schedule works whatever the scale of your scores.

Hill climbing works the same way: `HillClimbing.FirstImprovement`, `Stochastic`, `SteepestAscent` (needs `IEnumerableNeighbourhood<TState>`), `RandomRestart` (needs `IRandomisable<TState>`) and `RandomRestartSteepestAscent`. A missing capability is a compile error, not a runtime exception.

States that own a buffer (such as a tour) allocate it once: `Copy` creates the buffer when the destination has none, which happens only at start-up. See [`samples/`](samples) for Rastrigin (inline-array state) and the travelling salesman (buffer state).

### Delta evaluation

When a move changes a state only a little, score the change instead of the whole state. Implement `IIncrementalProblem<TState>` (`ProposeMove` returns the score change and remembers the move; `ApplyMove` applies it) and call `SimulatedAnnealing.RunIncremental`. A rejected move then costs no full evaluation and no copy. On the 60-city travelling-salesman sample, 2-opt delta evaluation runs about 5× faster than full evaluation. The running score is re-anchored with `Evaluate` once per batch and on every new best, so the reported best score is always exact.

### Static problems

A problem with no data of its own can be a type instead of an instance, using static abstract members (`IStaticProblem<TState>` and its enumerable and randomisable variants):

```csharp
SimulatedAnnealing.Run<Rastrigin, RastriginState>(ref best, options);
```

Use this only for data-free problems. A problem that holds data, such as a distance matrix, should use the instance API: data in static fields is shared by every run in the process, so concurrent runs with different data are unsafe.

### Testing an optimiser

```csharp
using Mountaineer.Testing;

var result = await Trial
    .Of(ctx =>
    {
        var problem = new Distance();
        var state = 0;
        return SimulatedAnnealing.Run(ref problem, ref state, new AnnealingOptions { Seed = ctx.Seed, Stop = ctx.Stop });
    })
    .Runs(100)
    .StopAfter(iterations: 20_000)
    .TargetScore(0)
    .RunAsync();

result.Should()
    .HaveSuccessRate(atLeast: 0.95)          // asserted on the Wilson lower bound
    .ConvergeWithin(iterations: 5_000)       // p90, seeded bootstrap interval
    .MatchBaseline("distance-annealing");    // committed JSON baseline in baselines/
```

Rewrite baselines deliberately with `MOUNTAINEER_UPDATE_BASELINES=1` (or a pattern such as `route-*`). CI never rewrites them; it writes a Markdown summary to `GITHUB_STEP_SUMMARY` and proposed baselines to `MOUNTAINEER_ARTIFACT_DIR`.

## Building

```bash
dotnet build
dotnet test --filter "Category!=Quality"                    # unit tests, net8.0 and net10.0
dotnet test tests/Mountaineer.QualityTests                   # quality and baseline tests
dotnet run -c Release --project benchmarks/Mountaineer.Benchmarks -- --filter '*'
```

## Specs

Specs are managed with [OpenSpec](https://github.com/Fission-AI/OpenSpec):

| Path | Contents |
| --- | --- |
| [`openspec/specs/`](openspec/specs) | Agreed behaviour, one folder per capability. Each has a `spec.md` (requirements and scenarios) and a `design.md` (API sketches and open questions). |
| [`openspec/changes/`](openspec/changes) | Proposed changes not yet agreed. Implemented changes are archived in `openspec/changes/archive/`. |

## Why Mountaineer.Testing?

Hill climbers are random, so one passing run proves little. `Mountaineer.Testing` runs an algorithm many times with fixed seeds, asserts on the results with confidence bounds, and compares them against committed baselines in CI, so a change that quietly makes an algorithm worse fails the build.

## Contributing

Contributions, ideas and feedback on the specs are welcome. Please read [CONTRIBUTING.md](CONTRIBUTING.md) and the [Code of Conduct](CODE_OF_CONDUCT.md) first. To report a security issue, see [SECURITY.md](SECURITY.md).

## License

Copyright (C) 2026 Mountaineer contributors.

Mountaineer is free software: you can redistribute it and/or modify it under the terms of the [GNU Lesser General Public License, version 3](LICENSE), as published by the Free Software Foundation (SPDX: `LGPL-3.0-only`). The LGPL builds on the [GNU General Public License, version 3](COPYING), which is included as well.

In short: you can use Mountaineer from any application, including closed-source and commercial ones, without that application becoming LGPL. Changes to Mountaineer itself must be shared under the same licence.

This program is distributed in the hope that it will be useful, but WITHOUT ANY WARRANTY; without even the implied warranty of MERCHANTABILITY or FITNESS FOR A PARTICULAR PURPOSE. See the [LICENSE](LICENSE) file for details.
