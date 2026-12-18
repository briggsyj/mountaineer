// Copyright (C) 2026 Mountaineer contributors
// SPDX-License-Identifier: LGPL-3.0-only

// Travelling salesman: the problem holds a distance matrix (passed by ref, never copied) and the
// state owns a buffer (allocated once at start-up, then reused through Copy).

using System;
using Mountaineer;

var problem = TravellingSalesman.RandomCities(count: 60, seed: 1);
var tour = problem.IdentityTour();
Console.WriteLine($"Initial tour length: {problem.Evaluate(in tour):F1}");

var annealing = SimulatedAnnealing.Run(ref problem, ref tour, AnnealingOptions.Create(new GeometricCooling(initial: 50.0, alpha: 0.998)) with
{
    Seed = 42,
    BatchSize = 200,
    Stop = Stop.After(iterations: 1_000_000, noImprovement: 200_000),
});
Console.WriteLine($"Simulated annealing:  {annealing.BestScore:F1} ({annealing.Iterations:N0} iterations, {annealing.StopReason})");

var polished = HillClimbing.SteepestAscent(ref problem, ref tour, new ClimbOptions());
Console.WriteLine($"Steepest-ascent 2-opt polish: {polished.BestScore:F1} ({polished.StopReason})");

var restartTour = problem.IdentityTour();
var restarts = HillClimbing.RandomRestartSteepestAscent(ref problem, ref restartTour, new RestartOptions { Seed = 3, Restarts = 5 });
Console.WriteLine($"Random-restart steepest ascent (5 restarts): {restarts.BestScore:F1}");

/// <summary>A tour stored in a buffer that the state owns.</summary>
public struct Tour
{
    public int[] Order;
}

/// <summary>Symmetric TSP with 2-opt neighbours.</summary>
public struct TravellingSalesman : IEnumerableNeighbourhood<Tour>, IRandomisable<Tour>
{
    private readonly double[] _distances;
    private readonly int _count;

    private TravellingSalesman(double[] distances, int count)
    {
        _distances = distances;
        _count = count;
    }

    public static TravellingSalesman RandomCities(int count, ulong seed)
    {
        var rng = new Rng(seed);
        var xs = new double[count];
        var ys = new double[count];
        for (var i = 0; i < count; i++)
        {
            xs[i] = rng.NextDouble() * 100;
            ys[i] = rng.NextDouble() * 100;
        }

        var d = new double[count * count];
        for (var i = 0; i < count; i++)
        {
            for (var j = 0; j < count; j++)
            {
                d[(i * count) + j] = Math.Sqrt(Math.Pow(xs[i] - xs[j], 2) + Math.Pow(ys[i] - ys[j], 2));
            }
        }

        return new TravellingSalesman(d, count);
    }

    public readonly Tour IdentityTour()
    {
        var order = new int[_count];
        for (var i = 0; i < _count; i++)
        {
            order[i] = i;
        }

        return new Tour { Order = order };
    }

    public readonly double Evaluate(in Tour state)
    {
        var order = state.Order;
        var length = 0.0;
        for (var i = 0; i < order.Length; i++)
        {
            var next = order[(i + 1) % order.Length];
            length += _distances[(order[i] * _count) + next];
        }

        return length;
    }

    public readonly void Neighbour(in Tour current, ref Tour candidate, ref Rng rng)
    {
        var i = rng.NextInt(_count);
        var j = rng.NextInt(_count);
        TwoOpt(in current, Math.Min(i, j), Math.Max(i, j), ref candidate);
    }

    public readonly void Copy(in Tour source, ref Tour destination)
    {
        destination.Order ??= new int[source.Order.Length];
        Array.Copy(source.Order, destination.Order, source.Order.Length);
    }

    // Neighbour index k maps to the pair (i, j) with 0 <= i < j < n.
    public readonly int NeighbourCount(in Tour current) => _count * (_count - 1) / 2;

    public readonly void Neighbour(in Tour current, int index, ref Tour candidate)
    {
        var i = 0;
        var remaining = index;
        while (remaining >= _count - 1 - i)
        {
            remaining -= _count - 1 - i;
            i++;
        }

        TwoOpt(in current, i, i + 1 + remaining, ref candidate);
    }

    public readonly void Randomise(ref Tour state, ref Rng rng)
    {
        var order = state.Order;
        for (var i = 0; i < order.Length; i++)
        {
            order[i] = i;
        }

        for (var i = order.Length - 1; i > 0; i--)
        {
            var j = rng.NextInt(i + 1);
            (order[i], order[j]) = (order[j], order[i]);
        }
    }

    private static void TwoOpt(in Tour current, int i, int j, ref Tour candidate)
    {
        Array.Copy(current.Order, candidate.Order, current.Order.Length);
        Array.Reverse(candidate.Order, i, j - i + 1);
    }
}
