// Copyright (C) 2026 Mountaineer contributors
// SPDX-License-Identifier: LGPL-3.0-only

// Rastrigin: a classic multimodal test function, minimised at the origin with score 0.
// The state is an inline array, so the whole search runs without touching the heap.

using System;
using System.Runtime.CompilerServices;
using Mountaineer;

var problem = new Rastrigin(step: 0.5);
var best = RastriginState.Random(seed: 7);

// No cooling schedule or temperature: the start temperature is estimated from the problem and the
// default schedule cools geometrically over the 2,000,000-iteration budget.
var options = new AnnealingOptions
{
    Seed = 42,
    Stop = Stop.After(iterations: 2_000_000, targetScore: 1e-6),
};

var observer = new ProgressPrinter();
var result = SimulatedAnnealing.Run(ref problem, ref best, options, ref observer);

Console.WriteLine($"Simulated annealing: best {result.BestScore:F6} after {result.Iterations:N0} iterations ({result.StopReason}, {result.Elapsed.TotalMilliseconds:F0} ms)");
Console.Write("Best state:");
for (var i = 0; i < RastriginState.Dimensions; i++)
{
    Console.Write($" {best.X[i]:F4}");
}

Console.WriteLine();

// The same problem as a type (static abstract members): nothing to construct or pass by ref.
// Fine here because Rastrigin carries no data; problems with data should use the instance API.
var staticBest = RastriginState.Random(seed: 7);
var staticResult = SimulatedAnnealing.Run<StaticRastrigin, RastriginState>(ref staticBest, options);
Console.WriteLine($"Static API, same seed: best {staticResult.BestScore:F6} (identical: {staticResult.BestScore == result.BestScore})");

/// <summary>Eight coordinates stored inline in the struct.</summary>
[InlineArray(RastriginState.Dimensions)]
public struct Vector8
{
    private double _element;
}

/// <summary>A point in 8-D space.</summary>
public struct RastriginState
{
    public const int Dimensions = 8;

    public Vector8 X;

    public static RastriginState Random(ulong seed)
    {
        var rng = new Rng(seed);
        var state = default(RastriginState);
        for (var i = 0; i < Dimensions; i++)
        {
            state.X[i] = (rng.NextDouble() * 10.24) - 5.12;
        }

        return state;
    }
}

/// <summary>The Rastrigin function on [-5.12, 5.12]^8.</summary>
public readonly struct Rastrigin : IProblem<RastriginState>
{
    private const double Bound = 5.12;
    private readonly double _step;

    public Rastrigin(double step) => _step = step;

    public double Evaluate(in RastriginState state)
    {
        var sum = 10.0 * RastriginState.Dimensions;
        for (var i = 0; i < RastriginState.Dimensions; i++)
        {
            var x = state.X[i];
            sum += (x * x) - (10.0 * Math.Cos(2.0 * Math.PI * x));
        }

        return sum;
    }

    public void Neighbour(in RastriginState current, ref RastriginState candidate, ref Rng rng)
    {
        candidate = current;
        var i = rng.NextInt(RastriginState.Dimensions);
        candidate.X[i] = Math.Clamp(candidate.X[i] + (((rng.NextDouble() * 2.0) - 1.0) * _step), -Bound, Bound);
    }

    public void Copy(in RastriginState source, ref RastriginState destination) => destination = source;
}

/// <summary>Rastrigin as a static problem, forwarding to the instance definition.</summary>
public struct StaticRastrigin : IStaticProblem<RastriginState>
{
    private static readonly Rastrigin Instance = new(step: 0.5);

    public static double Evaluate(in RastriginState state) => Instance.Evaluate(in state);

    public static void Neighbour(in RastriginState current, ref RastriginState candidate, ref Rng rng) =>
        Instance.Neighbour(in current, ref candidate, ref rng);

    public static void Copy(in RastriginState source, ref RastriginState destination) => destination = source;
}

/// <summary>Prints every 2,000th batch.</summary>
public struct ProgressPrinter : ISearchObserver<RastriginState>
{
    private int _batches;

    public void OnImproved(in RastriginState best, double score, long iteration)
    {
    }

    public void OnBatch(in SearchProgress progress)
    {
        if (_batches++ % 2_000 == 0)
        {
            Console.WriteLine($"  iteration {progress.Iteration,9:N0}  T={progress.Temperature,10:G4}  accepted={progress.AcceptanceRate,5:P0}  best={progress.BestScore:F4}");
        }
    }
}
