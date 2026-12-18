// Copyright (C) 2026 Mountaineer contributors
// SPDX-License-Identifier: LGPL-3.0-only

using System;
using System.Runtime.CompilerServices;
using BenchmarkDotNet.Attributes;

namespace Mountaineer.Benchmarks;

/// <summary>
/// Spec "Performance targets": simulated annealing on the same problem, Mountaineer versus a
/// conventional implementation (delegates, class state, System.Random). Target: at least 2× faster.
/// </summary>
[MemoryDiagnoser]
public class AnnealingBenchmark
{
    public const int Iterations = 200_000;

    /// <summary>
    /// Rastrigin is dominated by eight Math.Cos calls per evaluation, which cost the same in both
    /// implementations. Sphere (sum of squares) is cheap to evaluate, and Scalar (a 1-D quadratic)
    /// is almost free, so together they show how much of each run is library overhead.
    /// </summary>
    [Params("Rastrigin", "Sphere", "Scalar")]
    public string Problem { get; set; } = "Rastrigin";

    [Benchmark(Baseline = true, Description = "Conventional")]
    public double Conventional() => Problem == "Scalar"
        ? ConventionalAnnealing.RunScalar(seed: 42, Iterations)
        : ConventionalAnnealing.Run(seed: 42, Iterations, sphere: Problem == "Sphere");

    [Benchmark(Description = "Mountaineer")]
    public double Mountaineer()
    {
        var state = Rastrigin8.Start();
        var cooling = new GeometricCooling(0.999);
        var options = new AnnealingOptions
        {
            InitialTemperature = 10.0,
            Seed = 42,
            Stop = Stop.After(iterations: Iterations),
        };
        if (Problem == "Scalar")
        {
            var scalar = default(Scalar);
            var x = 3.0;
            return SimulatedAnnealing.Run(ref scalar, ref x, cooling, options).BestScore;
        }

        if (Problem == "Sphere")
        {
            var sphere = default(Sphere8);
            return SimulatedAnnealing.Run(ref sphere, ref state, cooling, options).BestScore;
        }

        var problem = default(Rastrigin8);
        return SimulatedAnnealing.Run(ref problem, ref state, cooling, options).BestScore;
    }
}

[InlineArray(Rastrigin8.Dimensions)]
public struct Vector8
{
    private double _element;
}

public struct Rastrigin8State
{
    public Vector8 X;
}

/// <summary>8-D Rastrigin as a Mountaineer struct problem.</summary>
public readonly struct Rastrigin8 : IProblem<Rastrigin8State>
{
    public const int Dimensions = 8;

    public static Rastrigin8State Start()
    {
        var s = default(Rastrigin8State);
        for (var i = 0; i < Dimensions; i++)
        {
            s.X[i] = 3.0;
        }

        return s;
    }

    public double Evaluate(in Rastrigin8State state)
    {
        var sum = 10.0 * Dimensions;
        for (var i = 0; i < Dimensions; i++)
        {
            var x = state.X[i];
            sum += (x * x) - (10.0 * Math.Cos(2.0 * Math.PI * x));
        }

        return sum;
    }

    public void Neighbour(in Rastrigin8State current, ref Rastrigin8State candidate, ref Rng rng)
    {
        candidate = current;
        var i = rng.NextInt(Dimensions);
        candidate.X[i] = Math.Clamp(candidate.X[i] + ((rng.NextDouble() * 2.0) - 1.0) * 0.5, -5.12, 5.12);
    }

    public void Copy(in Rastrigin8State source, ref Rastrigin8State destination) => destination = source;
}

/// <summary>1-D quadratic: almost no work per evaluation.</summary>
public readonly struct Scalar : IProblem<double>
{
    public double Evaluate(in double x) => x * x;

    public void Neighbour(in double current, ref double candidate, ref Rng rng) => candidate = current + (rng.NextDouble() - 0.5);

    public void Copy(in double source, ref double destination) => destination = source;
}

/// <summary>8-D sphere (sum of squares): a cheap objective that exposes per-iteration overhead.</summary>
public readonly struct Sphere8 : IProblem<Rastrigin8State>
{
    public double Evaluate(in Rastrigin8State state)
    {
        var sum = 0.0;
        for (var i = 0; i < Rastrigin8.Dimensions; i++)
        {
            sum += state.X[i] * state.X[i];
        }

        return sum;
    }

    public void Neighbour(in Rastrigin8State current, ref Rastrigin8State candidate, ref Rng rng) =>
        default(Rastrigin8).Neighbour(in current, ref candidate, ref rng);

    public void Copy(in Rastrigin8State source, ref Rastrigin8State destination) => destination = source;
}

/// <summary>
/// The kind of annealer most libraries ship: behaviour through delegates, state as an array,
/// <see cref="Random"/> for randomness, and a fresh copy for each best state.
/// </summary>
public static class ConventionalAnnealing
{
    public static double Run(int seed, int iterations, bool sphere = false)
    {
        Func<double[], double> evaluate = sphere ? Sphere : Rastrigin;
        Action<double[], double[], Random> neighbour = Neighbour;
        Func<double, double> cool = t => t * 0.999;

        var random = new Random(seed);
        var current = new double[8];
        Array.Fill(current, 3.0);
        var candidate = new double[8];
        var best = (double[])current.Clone();
        var currentScore = evaluate(current);
        var bestScore = currentScore;
        var temperature = 10.0;

        for (var it = 1; it <= iterations; it++)
        {
            neighbour(current, candidate, random);
            var score = evaluate(candidate);
            var delta = score - currentScore;
            if (delta <= 0 || random.NextDouble() < Math.Exp(-delta / temperature))
            {
                (current, candidate) = (candidate, current);
                currentScore = score;
                if (score < bestScore)
                {
                    bestScore = score;
                    best = (double[])current.Clone();
                }
            }

            if (it % 100 == 0)
            {
                temperature = cool(temperature);
            }
        }

        GC.KeepAlive(best);
        return bestScore;
    }

    /// <summary>The 1-D quadratic with class state.</summary>
    public static double RunScalar(int seed, int iterations)
    {
        Func<Box, double> evaluate = b => b.Value * b.Value;
        Action<Box, Box, Random> neighbour = (c, n, r) => n.Value = c.Value + (r.NextDouble() - 0.5);
        Func<double, double> cool = t => t * 0.999;

        var random = new Random(seed);
        var current = new Box { Value = 3.0 };
        var candidate = new Box();
        var best = new Box { Value = 3.0 };
        var currentScore = evaluate(current);
        var bestScore = currentScore;
        var temperature = 10.0;

        for (var it = 1; it <= iterations; it++)
        {
            neighbour(current, candidate, random);
            var score = evaluate(candidate);
            var delta = score - currentScore;
            if (delta <= 0 || random.NextDouble() < Math.Exp(-delta / temperature))
            {
                (current, candidate) = (candidate, current);
                currentScore = score;
                if (score < bestScore)
                {
                    bestScore = score;
                    best = new Box { Value = current.Value };
                }
            }

            if (it % 100 == 0)
            {
                temperature = cool(temperature);
            }
        }

        GC.KeepAlive(best);
        return bestScore;
    }

    private static double Rastrigin(double[] x)
    {
        var sum = 10.0 * x.Length;
        foreach (var v in x)
        {
            sum += (v * v) - (10.0 * Math.Cos(2.0 * Math.PI * v));
        }

        return sum;
    }

    private static double Sphere(double[] x)
    {
        var sum = 0.0;
        foreach (var v in x)
        {
            sum += v * v;
        }

        return sum;
    }

    private static void Neighbour(double[] current, double[] candidate, Random random)
    {
        Array.Copy(current, candidate, current.Length);
        var i = random.Next(current.Length);
        candidate[i] = Math.Clamp(candidate[i] + ((random.NextDouble() * 2.0) - 1.0) * 0.5, -5.12, 5.12);
    }
}

public sealed class Box
{
    public double Value;
}
