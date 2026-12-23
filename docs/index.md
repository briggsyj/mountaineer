---
title: Mountaineer
---

# Mountaineer

Mountaineer is a .NET library for **hill climbing** and **simulated annealing**. You describe a problem as a `struct`; Mountaineer searches for the best state it can find.

Problems, states, cooling schedules and observers are all structs supplied through generic type parameters, so the JIT compiles a specialised search loop for each combination. A search never boxes, and allocates nothing per iteration.

```csharp
var result = SimulatedAnnealing.Run(ref problem, ref best, new AnnealingOptions
{
    Seed = 42,
    Stop = Stop.After(iterations: 100_000, targetScore: 0),
});
```

[Get started](getting-started/quick-start.md){ .md-button .md-button--primary }
[Install](getting-started/installation.md){ .md-button }

## Where to go next

<div class="grid cards" markdown>

-   :lucide-rocket: **[Quick start](getting-started/quick-start.md)**

    Define a problem and solve it in about 20 lines.

-   :lucide-mountain: **[Guide](guide/problems.md)**

    Problems, algorithms, cooling, stop rules and performance.

-   :lucide-flask-conical: **[Testing](testing/index.md)**

    Test stochastic optimisers with statistics rather than luck.

-   :lucide-scroll-text: **[Specs](project/specs.md)**

    The agreed behaviour every implementation follows.

</div>

## Which algorithm should I use?

| If… | Start with |
| --- | --- |
| You are not sure, or the problem has many local optima | [`SimulatedAnnealing.Run`](guide/simulated-annealing.md) |
| A move changes only a small part of a large state | [`SimulatedAnnealing.RunIncremental`](guide/delta-evaluation.md) |
| The landscape is smooth, or you want to polish a good state | [`HillClimbing.FirstImprovement`](guide/hill-climbing.md) |
| The neighbourhood is small enough to scan in full | [`HillClimbing.SteepestAscent`](guide/hill-climbing.md) |
| Climbs are quick, but often get stuck | [`HillClimbing.RandomRestart`](guide/hill-climbing.md#random-restart) |

!!! note "Pre-1.0"

    The API may change between minor versions. This site describes the `main` branch, which can be ahead of the latest [release](https://github.com/briggsyj/mountaineer/releases).
