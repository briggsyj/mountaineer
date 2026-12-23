# Quick start

This page finds the integer closest to 137. It is a toy problem, but every search has the same three parts: a problem, a starting state and a set of options.

## 1. Define the problem

A problem is a `struct` that implements `IProblem<TState>`. It answers three questions: how good is a state, what is a random neighbour of it, and how is it copied?

```csharp
using System;
using Mountaineer;

public struct Distance : IProblem<int>
{
    // Lower is better by default.
    public double Evaluate(in int x) => Math.Abs(x - 137);

    // Write a random neighbour of `current` into `candidate`.
    public void Neighbour(in int current, ref int candidate, ref Rng rng) =>
        candidate = current + rng.NextInt(-3, 4);

    public void Copy(in int source, ref int destination) => destination = source;
}
```

## 2. Run a search

```csharp
var problem = new Distance();
var best = 0;

var result = SimulatedAnnealing.Run(ref problem, ref best, new AnnealingOptions
{
    Seed = 42,
    Stop = Stop.After(iterations: 100_000, targetScore: 0),
});

Console.WriteLine($"{best} (score {result.BestScore}, stopped by {result.StopReason})");
// 137 (score 0, stopped by TargetScore)
```

- `best` holds the starting state before the run and the best state found after it.
- The problem is passed by `ref`, so its data is never copied.
- There is no temperature to tune. Mountaineer estimates a starting temperature from the problem and cools over the iteration budget.
- The same seed always gives the same result on the same platform and runtime.

## 3. Try another algorithm

The same problem works with hill climbing:

```csharp
var climbed = 0;
var climb = HillClimbing.FirstImprovement(ref problem, ref climbed, new ClimbOptions
{
    Seed = 42,
    Stop = Stop.After(iterations: 10_000, targetScore: 0),
});
```

## Complete programs

- [Rastrigin](https://github.com/briggsyj/mountaineer/blob/main/dotnet/samples/Rastrigin/Program.cs): a continuous function with many local optima, using an inline-array state and an observer.
- [Travelling salesman](https://github.com/briggsyj/mountaineer/blob/main/dotnet/samples/TravellingSalesman/Program.cs): a tour held in a buffer, with 2-opt moves and delta evaluation.

Next, read [Defining a problem](../guide/problems.md).
