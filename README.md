<div align="center">

<img src="docs/assets/logo.svg" alt="" width="128" height="128">

# Mountaineer

**Fast, zero-allocation hill climbing and simulated annealing for .NET**

[![CI](https://github.com/briggsyj/mountaineer/actions/workflows/ci.yml/badge.svg?branch=main)](https://github.com/briggsyj/mountaineer/actions/workflows/ci.yml)
[![Release](https://img.shields.io/github/v/release/briggsyj/mountaineer?include_prereleases&sort=semver)](https://github.com/briggsyj/mountaineer/releases)
[![.NET](https://img.shields.io/badge/.NET-8%20%7C%2010-512BD4)](https://dotnet.microsoft.com/)
[![Licence: LGPL-3.0-only](https://img.shields.io/badge/licence-LGPL--3.0--only-blue)](LICENSE)

[**Documentation**](https://briggsyj.github.io/mountaineer/) ·
[Quick start](#quick-start) ·
[Samples](dotnet/samples) ·
[Contributing](#contributing) ·
[Licence](#licence)

</div>

Describe your problem as a `struct`, and Mountaineer searches for the best answer it can find. The JIT compiles a specialised search loop for each problem, with no boxing and no allocation per iteration.

- **Hill climbing:** first-improvement, stochastic, steepest-ascent and random-restart.
- **Simulated annealing:** works without tuning, with four cooling schedules when you want control.
- **Delta evaluation:** score only what a move changes, about 5× faster on the travelling-salesman sample.
- **Safe by design:** if a problem lacks what an algorithm needs, the code does not compile.
- **Repeatable:** every run is driven by a seed.
- **Testable:** [Mountaineer.Testing](https://briggsyj.github.io/mountaineer/testing/) checks stochastic optimisers with statistics, not luck.

> [!NOTE]
> Mountaineer is pre-1.0, so the API may change between minor versions.

## Quick start

Packages are on [GitHub releases](https://github.com/briggsyj/mountaineer/releases), not yet on NuGet. Download the `.nupkg` files into `./packages`, then:

```bash
dotnet nuget add source "$(pwd)/packages" --name mountaineer-local
dotnet add package Mountaineer --prerelease --source mountaineer-local
```

Define a problem and run a search:

```csharp
using System;
using Mountaineer;

var problem = new Distance();
var best = 0;

var result = SimulatedAnnealing.Run(ref problem, ref best, new AnnealingOptions
{
    Seed = 42,
    Stop = Stop.After(iterations: 100_000, targetScore: 0),
});

Console.WriteLine($"{best} (score {result.BestScore})");   // 137 (score 0)

// Find the integer closest to 137.
public struct Distance : IProblem<int>
{
    public double Evaluate(in int x) => Math.Abs(x - 137);

    public void Neighbour(in int current, ref int candidate, ref Rng rng) =>
        candidate = current + rng.NextInt(-3, 4);

    public void Copy(in int source, ref int destination) => destination = source;
}
```

The [documentation](https://briggsyj.github.io/mountaineer/) explains each part, helps you choose an algorithm and covers larger problems. For complete programs, see the [samples](dotnet/samples).

## Contributing

Bug reports, ideas and pull requests are welcome. [CONTRIBUTING.md](CONTRIBUTING.md) covers building, testing and proposing changes, and everyone taking part is expected to follow the [Code of Conduct](CODE_OF_CONDUCT.md). Please report security issues [privately](SECURITY.md).

Behaviour is agreed in [specs](openspec/specs) first. A [Rust port](openspec/changes/add-rust-port/proposal.md) that follows the same specs is proposed.

## Licence

Copyright (C) 2026 Mountaineer contributors. Licensed under the [GNU Lesser General Public License, version 3](LICENSE) (`LGPL-3.0-only`), which builds on the [GNU GPL, version 3](COPYING).

You can use Mountaineer from any application, including closed-source and commercial ones, without that application becoming LGPL. If you distribute a changed version of Mountaineer itself, you must share those changes under the same licence. There is no warranty; the licence has the full terms.
