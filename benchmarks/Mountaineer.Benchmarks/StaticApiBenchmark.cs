// Copyright (C) 2026 Mountaineer contributors
// SPDX-License-Identifier: LGPL-3.0-only

using BenchmarkDotNet.Attributes;

namespace Mountaineer.Benchmarks;

/// <summary>
/// Change add-static-problem-api, task 1.2: is the zero-size forwarding adapter as fast as calling
/// the problem directly? The instance run is what a dedicated static overload would compile to.
/// </summary>
[MemoryDiagnoser]
public class StaticApiBenchmark
{
    private static readonly GeometricCooling OptionsCooling = new GeometricCooling(0.999);

    private static readonly AnnealingOptions Options = new AnnealingOptions
    {
        InitialTemperature = 10.0,
        Seed = 42,
        Stop = Stop.After(iterations: AnnealingBenchmark.Iterations),
    };

    [Benchmark(Baseline = true, Description = "Instance problem")]
    public double Instance()
    {
        var problem = default(Rastrigin8);
        var state = Rastrigin8.Start();
        return SimulatedAnnealing.Run(ref problem, ref state, OptionsCooling, Options).BestScore;
    }

    [Benchmark(Description = "Static problem via adapter")]
    public double Static()
    {
        var state = Rastrigin8.Start();
        return SimulatedAnnealing.Run<StaticRastrigin8, Rastrigin8State, GeometricCooling>(ref state, OptionsCooling, Options).BestScore;
    }
}

/// <summary>The same Rastrigin, defined as a type.</summary>
public struct StaticRastrigin8 : IStaticProblem<Rastrigin8State>
{
    public static double Evaluate(in Rastrigin8State state) => default(Rastrigin8).Evaluate(in state);

    public static void Neighbour(in Rastrigin8State current, ref Rastrigin8State candidate, ref Rng rng) =>
        default(Rastrigin8).Neighbour(in current, ref candidate, ref rng);

    public static void Copy(in Rastrigin8State source, ref Rastrigin8State destination) => destination = source;
}
