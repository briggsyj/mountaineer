# Repeatable runs

Every random decision in a run comes from `Rng`, a small seeded generator (xoshiro256**). The same seed, problem, start and options give the same scores, counts and final state.

!!! warning "What is guaranteed"

    Exact repeatability holds for the same operating system and .NET version. The `Rng` stream itself is the same everywhere, but functions such as `Math.Exp` and `Math.Cos` can differ in the last bit between platforms. A run that stops on a time limit or a cancellation token is not repeatable.

## In your own code

- Use only the `rng` passed to your problem. `System.Random`, `Guid.NewGuid` and the clock all break repeatability.
- `Rng` is a mutable struct, so always pass it by `ref`. A copy repeats the same stream instead of advancing the original.
- Create one with `new Rng(seed)`. `default(Rng)` is not valid.

```csharp
var rng = new Rng(seed: 42);

ulong bits = rng.NextUInt64();
double unit = rng.NextDouble();      // [0, 1)
int index = rng.NextInt(10);         // [0, 10)
int offset = rng.NextInt(-3, 4);     // [-3, 4)
```

## Share one generator between runs

Each algorithm has an overload that takes a generator instead of creating one from `Seed`. Use it to draw a random start and then search from the same stream:

```csharp
var observer = default(NullObserver<int>);
var start = rng.NextInt(1_000);
HillClimbing.FirstImprovement(ref problem, ref start, options, ref rng, ref observer);
```

## Run searches in parallel

A run uses only the calling thread. To run several at once, give each its own seed, state and problem variable:

```csharp
var scores = new double[16];
Parallel.For(0, scores.Length, i =>
{
    var localProblem = new Distance();
    var localState = 0;
    var seeded = options with { Seed = (ulong)i };
    scores[i] = HillClimbing.FirstImprovement(ref localProblem, ref localState, seeded).BestScore;
});
```

Problems may share read-only data, such as a distance matrix. They must not share a problem variable that changes during the run, such as one that remembers a move for [delta evaluation](delta-evaluation.md).
