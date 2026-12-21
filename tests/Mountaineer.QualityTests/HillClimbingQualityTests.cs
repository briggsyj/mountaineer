// Copyright (C) 2026 Mountaineer contributors
// SPDX-License-Identifier: LGPL-3.0-only

using System.Threading.Tasks;
using Mountaineer.Testing;
using Xunit;

namespace Mountaineer.QualityTests;

/// <summary>
/// Quality and regression tests for every hill-climbing variant and for incremental annealing, so
/// that each algorithm has a committed baseline. See <see cref="AnnealingQualityTests"/> for how the
/// budgets are chosen.
/// </summary>
[Trait("Category", "Quality")]
public class HillClimbingQualityTests
{
    // The same schedule as the full-evaluation annealing test, so the two baselines are comparable.
    private static readonly GeometricCooling Cooling = new(alpha: 0.97);

    [Fact]
    public async Task First_improvement_converges_on_the_smooth_line()
    {
        var result = await Trial
            .Of(ctx =>
            {
                var problem = new SmoothLine();
                var state = SmoothLine.Start(ctx.Seed);
                var options = new ClimbOptions { Seed = ctx.Seed, Stop = ctx.Stop };
                return HillClimbing.FirstImprovement(ref problem, ref state, options);
            })
            .Runs(100)
            .StopAfter(iterations: 520)
            .TargetScore(0)
            .RunAsync();

        result.Should()
            .HaveSuccessRate(atLeast: 0.6)
            .MatchBaseline("first-improvement-smooth-line");
    }

    [Fact]
    public async Task Stochastic_converges_on_the_smooth_line()
    {
        var result = await Trial
            .Of(ctx =>
            {
                var problem = new SmoothLine();
                var state = SmoothLine.Start(ctx.Seed);
                var options = new ClimbOptions { Seed = ctx.Seed, StochasticSamples = 2, Stop = ctx.Stop };
                return HillClimbing.Stochastic(ref problem, ref state, options);
            })
            .Runs(100)
            .StopAfter(iterations: 300)
            .TargetScore(0)
            .RunAsync();

        result.Should()
            .HaveSuccessRate(atLeast: 0.6)
            .MatchBaseline("stochastic-smooth-line");
    }

    [Fact]
    public async Task Steepest_ascent_converges_on_the_smooth_line()
    {
        var result = await Trial
            .Of(ctx =>
            {
                var problem = new SmoothLine();
                var state = SmoothLine.Start(ctx.Seed);
                var options = new ClimbOptions { Seed = ctx.Seed, Stop = ctx.Stop };
                return HillClimbing.SteepestAscent(ref problem, ref state, options);
            })
            .Runs(100)
            .StopAfter(iterations: 146)
            .TargetScore(0)
            .RunAsync();

        result.Should()
            .HaveSuccessRate(atLeast: 0.6)
            .MatchBaseline("steepest-ascent-smooth-line");
    }

    [Fact]
    public async Task Restarted_steepest_ascent_escapes_the_local_minima()
    {
        var result = await Trial
            .Of(ctx =>
            {
                var problem = new RuggedLine();
                var state = 0;
                return HillClimbing.RandomRestartSteepestAscent(ref problem, ref state, new RestartOptions
                {
                    Seed = ctx.Seed,
                    Restarts = 140,
                    Stop = ctx.Stop,
                });
            })
            .Runs(100)
            .StopAfter(iterations: 50_000)
            .TargetScore(0)
            .RunAsync();

        result.Should()
            .HaveSuccessRate(atLeast: 0.6)
            .MatchBaseline("restart-steepest-rugged-line");
    }

    [Fact]
    public async Task Incremental_annealing_solves_the_rugged_line()
    {
        var result = await Trial
            .Of(ctx =>
            {
                var problem = new IncrementalRuggedLine();
                var state = 0;
                var options = new AnnealingOptions
                {
                    InitialTemperature = 20.0,
                    BatchSize = 50,
                    Seed = ctx.Seed,
                    Stop = ctx.Stop,
                };
                return SimulatedAnnealing.RunIncremental(ref problem, ref state, Cooling, options);
            })
            .Runs(100)
            .StopAfter(iterations: 1_500)
            .TargetScore(0)
            .RunAsync();

        result.Should()
            .HaveSuccessRate(atLeast: 0.7)
            .MatchBaseline("incremental-annealing-rugged-line", b => b
                .Track(m => m.SuccessRate, Tolerance.Absolute(0.05))
                .Track(m => m.MedianIterationsToConverge, Tolerance.Relative(0.15)));
    }
}
