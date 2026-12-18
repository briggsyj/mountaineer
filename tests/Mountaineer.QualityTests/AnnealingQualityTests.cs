// Copyright (C) 2026 Mountaineer contributors
// SPDX-License-Identifier: LGPL-3.0-only

using System;
using System.Threading.Tasks;
using Mountaineer.Testing;
using Xunit;

namespace Mountaineer.QualityTests;

/// <summary>
/// Quality and regression tests for the algorithms themselves, written with Mountaineer.Testing.
/// Baselines are committed in <c>baselines/</c>. Run with <c>dotnet test --filter Category=Quality</c>.
/// </summary>
[Trait("Category", "Quality")]
public class AnnealingQualityTests
{
    private static readonly GeometricCooling Cooling = new(alpha: 0.97);

    private static readonly AnnealingOptions Annealing = new() { InitialTemperature = 20.0, BatchSize = 50 };

    // Budgets are set so roughly 80% of runs succeed: a regression in either direction moves the
    // success rate, where a budget that every run beats easily would hide it.
    [Fact]
    public async Task Annealing_solves_the_rugged_line()
    {
        var result = await Trial
            .Of(ctx =>
            {
                var problem = new RuggedLine();
                var state = 0;
                return SimulatedAnnealing.Run(ref problem, ref state, Cooling, Annealing with { Seed = ctx.Seed, Stop = ctx.Stop });
            })
            .Runs(100)
            .StopAfter(iterations: 1_500)
            .TargetScore(0)
            .RunAsync();

        result.Should()
            .HaveSuccessRate(atLeast: 0.7)
            .MatchBaseline("annealing-rugged-line", b => b
                .Track(m => m.SuccessRate, Tolerance.Absolute(0.05))
                .Track(m => m.MedianIterationsToConverge, Tolerance.Relative(0.15)));
    }

    [Fact]
    public async Task Random_restart_escapes_the_local_minima()
    {
        var restart = await Trial
            .Of(ctx =>
            {
                var problem = new RuggedLine();
                var state = 0;
                return HillClimbing.RandomRestart(ref problem, ref state, new RestartOptions
                {
                    Seed = ctx.Seed,
                    Restarts = 60,
                    Stop = ctx.Stop,
                    RestartStop = Stop.After(noImprovement: 50),
                });
            })
            .Runs(100)
            .StopAfter(iterations: 50_000)
            .TargetScore(0)
            .RunAsync();

        restart.Should()
            .HaveSuccessRate(atLeast: 0.6)
            .MatchBaseline("restart-rugged-line");
    }
}

/// <summary>
/// Minimise a rugged function on the integers −500..500: a bowl centred at 137 with a ripple that
/// creates a local minimum every 10 steps. The optimum, 0, is at x = 137.
/// </summary>
public struct RuggedLine : IRandomisable<int>
{
    public readonly double Evaluate(in int x)
    {
        var d = x - 137;
        return Math.Abs(d) + (10 * (Math.Abs(d) % 10 == 0 ? 0 : 1));
    }

    public readonly void Neighbour(in int current, ref int candidate, ref Rng rng) =>
        candidate = Math.Clamp(current + rng.NextInt(-3, 4), -500, 500);

    public readonly void Copy(in int source, ref int destination) => destination = source;

    public readonly void Randomise(ref int state, ref Rng rng) => state = rng.NextInt(-500, 501);
}
