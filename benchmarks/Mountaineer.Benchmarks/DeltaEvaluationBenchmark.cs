// Copyright (C) 2026 Mountaineer contributors
// SPDX-License-Identifier: LGPL-3.0-only

using System;
using BenchmarkDotNet.Attributes;

namespace Mountaineer.Benchmarks;

/// <summary>
/// Full evaluation (<see cref="SimulatedAnnealing.Run{TProblem, TState}(ref TProblem, ref TState, in AnnealingOptions)"/>)
/// against delta evaluation (<see cref="SimulatedAnnealing.RunIncremental{TProblem, TState}(ref TProblem, ref TState, in AnnealingOptions)"/>)
/// on a 2-opt travelling salesman, where a full evaluation is O(n) and a delta O(1).
/// </summary>
[MemoryDiagnoser]
public class DeltaEvaluationBenchmark
{
    public const int Iterations = 200_000;

    private static readonly AnnealingOptions Options = new()
    {
        InitialTemperature = 20.0,
        Seed = 42,
        Stop = Stop.After(iterations: Iterations),
    };

    [Params(50, 200)]
    public int Cities { get; set; } = 50;

    [Benchmark(Baseline = true, Description = "Full evaluation")]
    public double Full()
    {
        var problem = Tsp.Random(Cities, seed: 1);
        var tour = problem.Identity();
        return SimulatedAnnealing.Run(ref problem, ref tour, Options).BestScore;
    }

    [Benchmark(Description = "Delta evaluation")]
    public double Incremental()
    {
        var problem = Tsp.Random(Cities, seed: 1);
        var tour = problem.Identity();
        return SimulatedAnnealing.RunIncremental(ref problem, ref tour, Options).BestScore;
    }
}

public struct TspTour
{
    public int[] Order;
}

/// <summary>Symmetric Euclidean TSP with 2-opt moves, implemented for both evaluation styles.</summary>
public struct Tsp : IIncrementalProblem<TspTour>
{
    private readonly double[] _d;
    private readonly int _n;
    private int _i;
    private int _j;

    private Tsp(double[] d, int n)
    {
        _d = d;
        _n = n;
        _i = 0;
        _j = 0;
    }

    public static Tsp Random(int n, ulong seed)
    {
        var rng = new Rng(seed);
        var xs = new double[n];
        var ys = new double[n];
        for (var k = 0; k < n; k++)
        {
            xs[k] = rng.NextDouble() * 100;
            ys[k] = rng.NextDouble() * 100;
        }

        var d = new double[n * n];
        for (var a = 0; a < n; a++)
        {
            for (var b = 0; b < n; b++)
            {
                d[(a * n) + b] = Math.Sqrt(((xs[a] - xs[b]) * (xs[a] - xs[b])) + ((ys[a] - ys[b]) * (ys[a] - ys[b])));
            }
        }

        return new Tsp(d, n);
    }

    public readonly TspTour Identity()
    {
        var order = new int[_n];
        for (var k = 0; k < _n; k++)
        {
            order[k] = k;
        }

        return new TspTour { Order = order };
    }

    public readonly double Evaluate(in TspTour state)
    {
        var o = state.Order;
        var length = _d[(o[_n - 1] * _n) + o[0]];
        for (var k = 0; k < _n - 1; k++)
        {
            length += _d[(o[k] * _n) + o[k + 1]];
        }

        return length;
    }

    public readonly void Neighbour(in TspTour current, ref TspTour candidate, ref Rng rng)
    {
        var a = rng.NextInt(_n);
        var b = rng.NextInt(_n);
        Array.Copy(current.Order, candidate.Order, _n);
        Array.Reverse(candidate.Order, Math.Min(a, b), Math.Abs(a - b) + 1);
    }

    public readonly void Copy(in TspTour source, ref TspTour destination)
    {
        destination.Order ??= new int[source.Order.Length];
        Array.Copy(source.Order, destination.Order, source.Order.Length);
    }

    public double ProposeMove(in TspTour current, ref Rng rng)
    {
        var a = rng.NextInt(_n);
        var b = rng.NextInt(_n);
        _i = Math.Min(a, b);
        _j = Math.Max(a, b);
        if (_i == _j || (_i == 0 && _j == _n - 1))
        {
            return 0.0;
        }

        var o = current.Order;
        var p = o[(_i - 1 + _n) % _n];
        var q = o[_i];
        var r = o[_j];
        var s = o[(_j + 1) % _n];
        return _d[(p * _n) + r] + _d[(q * _n) + s] - _d[(p * _n) + q] - _d[(r * _n) + s];
    }

    public readonly void ApplyMove(ref TspTour state) => Array.Reverse(state.Order, _i, _j - _i + 1);
}
