# Mountaineer

Fast, zero-allocation hill climbing and simulated annealing for .NET.

Problems, states, cooling schedules and observers are all `struct`s supplied through generic type parameters, so the JIT specialises and inlines each combination. A search never boxes and allocates nothing per iteration.

## Example

Define a problem as a struct, then run an algorithm on it. The best state comes back in the state variable.

```csharp
using System;
using Mountaineer;

public struct Distance : IProblem<int>
{
    public double Evaluate(in int x) => Math.Abs(x - 137);

    public void Neighbour(in int current, ref int candidate, ref Rng rng) =>
        candidate = current + rng.NextInt(-3, 4);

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

Hill climbing works the same way, through `HillClimbing`.

## More

- [Guide and full feature list](https://github.com/briggsyj/mountaineer#readme)
- [Samples](https://github.com/briggsyj/mountaineer/tree/main/dotnet/samples)
- [Mountaineer.Testing](https://github.com/briggsyj/mountaineer/blob/main/dotnet/src/Mountaineer.Testing/README.md): statistical assertions and regression baselines for stochastic optimisers.
- [Release notes](https://github.com/briggsyj/mountaineer/releases)

Mountaineer is pre-1.0, so the API may change between minor versions.

## Licence

LGPL-3.0-only. You can use Mountaineer from any application, including closed-source ones; changes to Mountaineer itself must be shared under the same licence.
