// Copyright (C) 2026 Mountaineer contributors
// SPDX-License-Identifier: LGPL-3.0-only

using System;
using System.Threading;
using Xunit;

namespace Mountaineer.Tests;

/// <summary>Regression tests for issues raised in the first review of the core library.</summary>
public class ReviewRegressionTests
{
    /*
     * Time-limit tests assert on evaluations, not wall-clock overshoot: loaded CI runners can stall a
     * thread for a second, but a run that checks the clock mid-scan always stops long before one full
     * scan of HugeNeighbourhood (100 million evaluations, several seconds of work). Each run also has
     * an iteration cap, so a broken time limit or cancellation fails the test instead of hanging it.
     */

    [Fact]
    public void Time_limit_interrupts_a_wide_steepest_ascent_scan()
    {
        var problem = new HugeNeighbourhood();
        var state = 1L;
        var limit = TimeSpan.FromMilliseconds(50);
        var result = HillClimbing.SteepestAscent(ref problem, ref state, new ClimbOptions { Stop = Stop.After(time: limit).OrAfter(iterations: 2) });

        Assert.Equal(StopReason.TimeLimit, result.StopReason);
        Assert.True(result.Evaluations < HugeNeighbourhood.Width, $"{result.Evaluations} evaluations: the first scan was not interrupted");
        Assert.Equal(1L, state); // the partial scan found nothing better, so the start state stands
    }

    [Fact]
    public void Cancellation_interrupts_a_large_stochastic_sample()
    {
        // Cancel from inside the run so the test does not depend on timer threads under load.
        using var cts = new CancellationTokenSource();
        var problem = new CancelsPartWay { Source = cts, CancelAfter = 10_000 };
        var state = 1L;
        var result = HillClimbing.Stochastic(ref problem, ref state, new ClimbOptions
        {
            StochasticSamples = 100_000_000,
            Stop = Stop.When(cts.Token).OrAfter(iterations: 2),
        });

        Assert.Equal(StopReason.Cancelled, result.StopReason);
        Assert.Equal(0, result.Iterations); // the first, partial iteration is abandoned
        Assert.InRange(problem.EvaluationsAfterCancel, 0, 255);
    }

    [Fact]
    public void Time_limit_interrupts_restarted_steepest_ascent()
    {
        var problem = new HugeNeighbourhood();
        var state = 1L;
        var limit = TimeSpan.FromMilliseconds(50);
        var result = HillClimbing.RandomRestartSteepestAscent(ref problem, ref state, new RestartOptions { Restarts = 5, Stop = Stop.After(time: limit).OrAfter(iterations: 2) });

        Assert.Equal(StopReason.TimeLimit, result.StopReason);
        Assert.True(result.Evaluations < HugeNeighbourhood.Width, $"{result.Evaluations} evaluations: the first scan was not interrupted");
    }

    [Fact]
    public void NaN_scores_are_treated_as_the_worst_possible_score()
    {
        var problem = new NaNOnOdd();
        var options = new ClimbOptions { Seed = 3, Stop = Stop.After(iterations: 5_000, targetScore: 0) };

        var state = 1L; // starts on a NaN
        var first = HillClimbing.FirstImprovement(ref problem, ref state, options);
        Assert.Equal(0, first.BestScore);
        Assert.Equal(0L, state);

        state = 1L;
        var steepest = HillClimbing.SteepestAscent(ref problem, ref state, options);
        Assert.False(double.IsNaN(steepest.BestScore));
        Assert.Equal(0L, state & 1);

        state = 1L;
        var stochastic = HillClimbing.Stochastic(ref problem, ref state, options);
        Assert.Equal(0, stochastic.BestScore);

        state = 1L;
        var annealing = SimulatedAnnealing.Run(ref problem, ref state, new GeometricCooling(0.95), new AnnealingOptions
        {
            InitialTemperature = 5,
            Seed = 3,
            Stop = Stop.After(iterations: 20_000, targetScore: 0),
        });
        Assert.Equal(0, annealing.BestScore);
        Assert.Equal(0L, state);

        state = 1L;
        var restart = HillClimbing.RandomRestart(ref problem, ref state, new RestartOptions { Seed = 3, Restarts = 5, RestartStop = Stop.After(iterations: 500) });
        Assert.False(double.IsNaN(restart.BestScore));
        Assert.Equal(0L, state & 1);
    }

    [Fact]
    public void Stop_rules_are_validated_whichever_way_they_are_built()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => Stop.After(iterations: 10).OrNoImprovementFor(0));
        Assert.Throws<ArgumentOutOfRangeException>(() => Stop.After(iterations: 10).OrAfter(-1));
        Assert.Throws<ArgumentOutOfRangeException>(() => Stop.AtScore(0).OrAfter(TimeSpan.FromSeconds(-1)));
        Assert.Throws<ArgumentOutOfRangeException>(() => new Stop { MaxIterations = -1 });
        Assert.Throws<ArgumentOutOfRangeException>(() => new Stop { NoImprovementLimit = 0 });
        Assert.Throws<ArgumentOutOfRangeException>(() => new Stop { TimeLimit = TimeSpan.FromTicks(-1) });
    }

    [Fact]
    public void Default_cooling_schedule_is_rejected()
    {
        var problem = new Lattice(target: 0);
        var state = default(LatticeState);
        var ex = Assert.Throws<InvalidOperationException>(() => SimulatedAnnealing.Run(ref problem, ref state, default(GeometricCooling), new AnnealingOptions { Stop = Stop.After(iterations: 1_000) }));
        Assert.Contains("default-constructed", ex.Message, StringComparison.Ordinal);
        Assert.Throws<ArgumentOutOfRangeException>(() => SimulatedAnnealing.Run(ref problem, ref state, new AnnealingOptions { InitialTemperature = -1, Stop = Stop.After(iterations: 10) }));
    }

    [Fact]
    public void Adaptive_cooling_stays_within_its_bounds()
    {
        var cooling = new AdaptiveCooling(targetAcceptance: 0.5, gain: 50, minimum: 0.01, maximum: 10);
        var t = 1.0;
        for (var i = 0; i < 100; i++)
        {
            // Nothing accepted: heat up as fast as allowed.
            t = cooling.Next(new CoolingStep(t, InitialTemperature: 1.0, i, AcceptanceRate: 0.0));
        }

        Assert.Equal(10, t);
        for (var i = 0; i < 100; i++)
        {
            // Everything accepted: cool down as fast as allowed.
            t = cooling.Next(new CoolingStep(t, InitialTemperature: 1.0, i, AcceptanceRate: 1.0));
        }

        Assert.Equal(0.01, t);
        Assert.Throws<ArgumentOutOfRangeException>(() => new AdaptiveCooling(minimum: 2.0));
        Assert.Throws<ArgumentOutOfRangeException>(() => new AdaptiveCooling(maximum: 0.5));
    }

    [Theory]
    [InlineData(Objective.Minimise)]
    [InlineData(Objective.Maximise)]
    public void Results_report_the_objective_they_ran_with(Objective objective)
    {
        var problem = new MinimalProblem();
        var state = 0;
        var climb = HillClimbing.FirstImprovement(ref problem, ref state, new ClimbOptions { Objective = objective, Stop = Stop.After(iterations: 10) });
        var anneal = SimulatedAnnealing.Run(ref problem, ref state, new GeometricCooling(0.9), new AnnealingOptions { InitialTemperature = 1, Objective = objective, Stop = Stop.After(iterations: 10) });

        Assert.Equal(objective, climb.Objective);
        Assert.Equal(objective, anneal.Objective);
    }

    [Fact]
    public void Rng_rejects_an_empty_range_with_a_clear_message()
    {
        var rng = new Rng(1);
        var ex = Assert.Throws<ArgumentOutOfRangeException>(() => rng.NextInt(0));
        Assert.Contains("positive", ex.Message, StringComparison.Ordinal);
    }
}
