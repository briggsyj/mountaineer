# Static problems

A problem with no data of its own can be a *type* rather than an instance, using static abstract members. There is then nothing to construct or pass by `ref`.

```csharp
public struct Parabola : IStaticProblem<double>
{
    public static double Evaluate(in double x) => (x - 3) * (x - 3);

    public static void Neighbour(in double current, ref double candidate, ref Rng rng) =>
        candidate = current + rng.NextDouble() - 0.5;

    public static void Copy(in double source, ref double destination) => destination = source;
}
```

Name the problem and state types in the call:

```csharp
var best = 0.0;
SimulatedAnnealing.Run<Parabola, double>(ref best, new AnnealingOptions
{
    Seed = 42,
    Stop = Stop.After(iterations: 100_000),
});
```

`IStaticEnumerableNeighbourhood<TState>` and `IStaticRandomisable<TState>` are the static forms of the [extra capabilities](problems.md#extra-capabilities). There is no static form of delta evaluation, because the problem has nowhere to remember a move.

!!! warning "Only for problems without data"

    Data in static fields is shared by every run in the process, so concurrent runs with different data would overwrite each other. If your problem needs data, use the instance API.
