// Copyright (C) 2026 Mountaineer contributors
// SPDX-License-Identifier: LGPL-3.0-only

using System;
using System.Threading;
using Xunit;

namespace Mountaineer.Tests;

/// <summary>Spec: stopping rules.</summary>
public class StopRuleTests
{
    private static AnnealingOptions<GeometricCooling> Anneal(Stop stop) =>
        AnnealingOptions.Create(new GeometricCooling(2.0, 0.99)) with { Seed = 9, Stop = stop };

    [Fact]
    public void Target_reached_before_iteration_limit_reports_target()
    {
        var problem = new Lattice(target: 3);
        var state = default(LatticeState);
        var result = SimulatedAnnealing.Run(ref problem, ref state, Anneal(Stop.After(iterations: 1_000_000, targetScore: 0)));

        Assert.Equal(StopReason.TargetScore, result.StopReason);
        Assert.True(result.Iterations < 1_000_000);
    }

    [Fact]
    public void Iteration_limit_reached_first_reports_iterations()
    {
        var problem = new Lattice(target: 1_000);
        var state = default(LatticeState);
        var result = SimulatedAnnealing.Run(ref problem, ref state, Anneal(Stop.After(iterations: 500, targetScore: 0)));

        Assert.Equal(StopReason.MaxIterations, result.StopReason);
        Assert.Equal(500, result.Iterations);
    }

    [Fact]
    public void Time_limit_stops_the_run()
    {
        var problem = new Lattice(target: 1_000_000_000);
        var state = default(LatticeState);
        var result = HillClimbing.FirstImprovement(ref problem, ref state, new ClimbOptions { Stop = Stop.After(time: TimeSpan.FromMilliseconds(50)) });

        Assert.Equal(StopReason.TimeLimit, result.StopReason);
        Assert.True(result.Elapsed >= TimeSpan.FromMilliseconds(50));
    }

    [Fact]
    public void Time_limit_is_honoured_inside_a_wide_steepest_ascent_scan()
    {
        // One iteration scans a million neighbours. Checking the clock per iteration overshot a
        // 50 ms limit by seconds, so the clock must be checked between evaluations.
        var problem = new WideNeighbourhood();
        var state = 0L;
        var result = HillClimbing.SteepestAscent(ref problem, ref state, new ClimbOptions { Stop = Stop.After(time: TimeSpan.FromMilliseconds(50)) });

        Assert.Equal(StopReason.TimeLimit, result.StopReason);
        Assert.True(result.Elapsed < TimeSpan.FromSeconds(1), $"Ran for {result.Elapsed.TotalMilliseconds} ms.");
        Assert.True(result.Evaluations < WideNeighbourhood.Width, "The run should stop part-way through the first scan.");
    }

    [Fact]
    public void Cancellation_is_honoured_inside_a_large_stochastic_sample()
    {
        // One iteration samples a million neighbours. Cancelling after 1,000 evaluations must stop the
        // run within one clock interval, not at the end of the sample.
        using var canceller = new EvaluationCanceller(cancelAt: 1_000);
        var problem = new WideNeighbourhood { Canceller = canceller };
        var state = 0L;
        var result = HillClimbing.Stochastic(ref problem, ref state, new ClimbOptions
        {
            StochasticSamples = WideNeighbourhood.Width,
            Stop = Stop.When(canceller.Token),
        });

        Assert.Equal(StopReason.Cancelled, result.StopReason);
        Assert.InRange(result.Evaluations, 1_000, 1_000 + (2 * 256));
    }

    [Fact]
    public void Results_report_the_objective_they_optimised()
    {
        var problem = new Lattice(target: 3);
        var state = default(LatticeState);
        var climb = HillClimbing.FirstImprovement(ref problem, ref state, new ClimbOptions { Objective = Objective.Maximise, Stop = Stop.After(iterations: 10) });
        var anneal = SimulatedAnnealing.Run(ref problem, ref state, Anneal(Stop.After(iterations: 10)));

        Assert.Equal(Objective.Maximise, climb.Objective);
        Assert.Equal(Objective.Minimise, anneal.Objective);
    }

    [Fact]
    public void No_improvement_limit_stops_the_run()
    {
        var problem = new Lattice(target: 0);
        var state = default(LatticeState); // already optimal
        var result = HillClimbing.FirstImprovement(ref problem, ref state, new ClimbOptions { Stop = Stop.After(noImprovement: 250) });

        Assert.Equal(StopReason.NoImprovement, result.StopReason);
        Assert.Equal(250, result.Iterations);
    }

    [Fact]
    public void Cancellation_stops_the_run()
    {
        using var cts = new CancellationTokenSource();
        var problem = new Lattice(target: 1_000_000_000);
        var state = default(LatticeState);
        cts.CancelAfter(TimeSpan.FromMilliseconds(30));
        var result = HillClimbing.Stochastic(ref problem, ref state, new ClimbOptions { Stop = Stop.When(cts.Token).OrAfter(TimeSpan.FromMinutes(1)) });

        Assert.Equal(StopReason.Cancelled, result.StopReason);
    }

    [Fact]
    public void Already_at_target_stops_immediately()
    {
        var problem = new Lattice(target: 0);
        var state = default(LatticeState);
        var result = HillClimbing.FirstImprovement(ref problem, ref state, new ClimbOptions { Stop = Stop.AtScore(0).OrAfter(10) });

        Assert.Equal(StopReason.TargetScore, result.StopReason);
        Assert.Equal(0, result.Iterations);
    }

    [Fact]
    public void A_run_without_any_rule_is_rejected()
    {
        var problem = new Lattice(target: 0);
        var state = default(LatticeState);
        Assert.Throws<ArgumentException>(() => HillClimbing.FirstImprovement(ref problem, ref state, new ClimbOptions()));
        Assert.Throws<ArgumentException>(() => SimulatedAnnealing.Run(ref problem, ref state, AnnealingOptions.Create(new GeometricCooling(1, 0.5))));
        Assert.Throws<ArgumentException>(() => HillClimbing.RandomRestart(ref problem, ref state, new RestartOptions()));
    }

    [Fact]
    public void Fluent_stop_builders_combine_rules()
    {
        using var cts = new CancellationTokenSource();
        var stop = Stop.After(iterations: 5).OrAtScore(1).OrAfter(TimeSpan.FromSeconds(2)).OrNoImprovementFor(7).OrWhen(cts.Token);

        Assert.Equal(5, stop.MaxIterations);
        Assert.Equal(1, stop.TargetScore);
        Assert.Equal(TimeSpan.FromSeconds(2), stop.TimeLimit);
        Assert.Equal(7, stop.NoImprovementLimit);
        Assert.True(stop.HasAnyRule);
        Assert.False(default(Stop).HasAnyRule);
    }
}
