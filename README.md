# Mountaineer

[![CI](https://github.com/briggsyj/mountaineer/actions/workflows/ci.yml/badge.svg?branch=main)](https://github.com/briggsyj/mountaineer/actions/workflows/ci.yml)
[![CodeQL](https://github.com/briggsyj/mountaineer/actions/workflows/codeql.yml/badge.svg?branch=main)](https://github.com/briggsyj/mountaineer/actions/workflows/codeql.yml)
[![Release](https://img.shields.io/github/v/release/briggsyj/mountaineer?include_prereleases&sort=semver)](https://github.com/briggsyj/mountaineer/releases)
[![.NET](https://img.shields.io/badge/.NET-8%20%7C%2010-512BD4)](https://dotnet.microsoft.com/)
[![Licence: LGPL-3.0-only](https://img.shields.io/badge/licence-LGPL--3.0--only-blue)](https://github.com/briggsyj/mountaineer/blob/main/LICENSE)

Fast, zero-allocation hill climbing and simulated annealing for .NET, with a companion package for testing stochastic optimisers properly.

Problems, states, cooling schedules and observers are all `struct`s supplied through generic type parameters, so the JIT specialises and inlines each combination. A search never boxes and allocates nothing per iteration.

> [!NOTE]
> Mountaineer is pre-1.0. The API may change between minor versions, and packages are published as [GitHub releases](https://github.com/briggsyj/mountaineer/releases) only, not yet on NuGet.

## Features

- **Hill climbing:** first-improvement, stochastic, steepest-ascent and random-restart.
- **Simulated annealing** with geometric, linear, logarithmic and adaptive cooling. No temperature to tune: the start temperature is estimated from sampled moves.
- **Delta evaluation** for problems where a move changes a state only a little (about 5× faster on the travelling-salesman sample).
- **Compile-time capabilities:** an algorithm that needs more from a problem says so in its generic constraints, so a mismatch is a compile error, not a runtime exception.
- **Repeatable runs:** all randomness comes from a seeded struct `Rng`.
- **[Mountaineer.Testing](https://github.com/briggsyj/mountaineer/blob/main/src/Mountaineer.Testing/README.md):** run an optimiser many times, assert on confidence bounds and compare against committed baselines in CI.

## Packages

| Package | Purpose |
| --- | --- |
| `Mountaineer` | The search algorithms, problem interfaces, cooling schedules, stop rules and `Rng`. |
| `Mountaineer.Testing` | Statistical trial runner, confidence-bound assertions and regression baselines. Works with any test framework. |

Both target .NET 8 and .NET 10, and have no third-party dependencies.

## Installation

Until the packages are on NuGet, download the `.nupkg` files from the [latest release](https://github.com/briggsyj/mountaineer/releases) into a folder, then add that folder as a package source:

```bash
dotnet nuget add source ./packages --name mountaineer-local
dotnet add package Mountaineer --prerelease --source mountaineer-local
dotnet add package Mountaineer.Testing --prerelease --source mountaineer-local   # in test projects
```

Each release also attaches symbol packages (`.snupkg`) and build provenance attestations, which you can check with `gh attestation verify <file> --repo briggsyj/mountaineer`.

## Quick start

Define a problem as a struct, then run an algorithm on it. The problem and state are passed by `ref`: the problem's data is never copied, and the best state comes back in the state variable.

```csharp
using System;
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

To choose the schedule and starting temperature yourself:

```csharp
var options = new AnnealingOptions { Seed = 42, InitialTemperature = 10, Stop = Stop.After(iterations: 100_000) };
SimulatedAnnealing.Run(ref problem, ref best, new AdaptiveCooling(targetAcceptance: 0.3), options);
```

Schedules describe the shape of the cooling relative to the starting temperature, so the same schedule works whatever the scale of your scores.

Hill climbing works the same way: `HillClimbing.FirstImprovement`, `Stochastic`, `SteepestAscent` (needs `IEnumerableNeighbourhood<TState>`), `RandomRestart` (needs `IRandomisable<TState>`) and `RandomRestartSteepestAscent`.

See [`samples/`](https://github.com/briggsyj/mountaineer/tree/main/samples) for complete programs: Rastrigin (inline-array state) and the travelling salesman (buffer state with 2-opt delta evaluation).

## Guide

### Delta evaluation

When a move changes a state only a little, score the change instead of the whole state. Implement `IIncrementalProblem<TState>` (`ProposeMove` returns the score change and remembers the move; `ApplyMove` applies it) and call `SimulatedAnnealing.RunIncremental`. A rejected move then costs no full evaluation and no copy. The running score is re-anchored with `Evaluate` once per batch and on every new best, so the reported best score is always exact.

### Large states

States that own a buffer (such as a tour) allocate it once: `Copy` creates the buffer when the destination has none, which happens only at start-up.

### Static problems

A problem with no data of its own can be a type instead of an instance, using static abstract members (`IStaticProblem<TState>` and its enumerable and randomisable variants):

```csharp
SimulatedAnnealing.Run<Rastrigin, RastriginState>(ref best, options);
```

Use this only for data-free problems. Data in static fields is shared by every run in the process, so concurrent runs with different data are unsafe; use the instance API instead.

### Testing an optimiser

Hill climbers are random, so one passing run proves little. `Mountaineer.Testing` runs an algorithm many times with fixed seeds and asserts on confidence bounds:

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

Rewrite baselines deliberately with `MOUNTAINEER_UPDATE_BASELINES=1` (or a pattern such as `route-*`). CI never rewrites them. See the [package README](https://github.com/briggsyj/mountaineer/blob/main/src/Mountaineer.Testing/README.md) for details.

## Documentation

- [Specs](https://github.com/briggsyj/mountaineer/tree/main/openspec/specs): the agreed behaviour of each capability, managed with [OpenSpec](https://github.com/Fission-AI/OpenSpec).
- [Release notes](https://github.com/briggsyj/mountaineer/releases) and the [release process](https://github.com/briggsyj/mountaineer/blob/main/docs/releasing.md).
- [Samples](https://github.com/briggsyj/mountaineer/tree/main/samples) and [benchmarks](https://github.com/briggsyj/mountaineer/tree/main/benchmarks).

## Versioning

Mountaineer follows [Semantic Versioning](https://semver.org/). Pre-releases carry a suffix (`1.0.0-beta.1`, `1.0.0-rc.1`) and are marked as pre-releases on GitHub. Until 1.0, a minor version may include breaking changes; these are called out in the release notes.

## Building from source

Install the .NET 8 and .NET 10 SDKs, then:

```bash
dotnet build
dotnet test --filter "Category!=Quality"       # unit tests, net8.0 and net10.0
dotnet test tests/Mountaineer.QualityTests      # quality and baseline tests
dotnet run -c Release --project benchmarks/Mountaineer.Benchmarks -- --filter '*'
```

## Contributing

Bug reports, feedback on the specs and pull requests are welcome. Please read [CONTRIBUTING.md](https://github.com/briggsyj/mountaineer/blob/main/CONTRIBUTING.md) and the [Code of Conduct](https://github.com/briggsyj/mountaineer/blob/main/CODE_OF_CONDUCT.md) first. To report a security issue, see [SECURITY.md](https://github.com/briggsyj/mountaineer/blob/main/SECURITY.md).

## Licence

Copyright (C) 2026 Mountaineer contributors.

Mountaineer is licensed under the [GNU Lesser General Public License, version 3](https://github.com/briggsyj/mountaineer/blob/main/LICENSE) (`LGPL-3.0-only`), which builds on the [GNU GPL, version 3](https://github.com/briggsyj/mountaineer/blob/main/COPYING).

In short: you can use Mountaineer from any application, including closed-source and commercial ones, without that application becoming LGPL. Changes to Mountaineer itself must be shared under the same licence. Mountaineer is distributed WITHOUT ANY WARRANTY; see the licence for details.
