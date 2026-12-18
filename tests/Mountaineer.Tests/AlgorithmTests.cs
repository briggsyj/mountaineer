// Copyright (C) 2026 Mountaineer contributors
// SPDX-License-Identifier: LGPL-3.0-only

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Xunit;

namespace Mountaineer.Tests;

/// <summary>Spec: hill-climbing variants, simulated annealing, configuration, results, observers.</summary>
public class AlgorithmTests
{
    private static readonly ClimbOptions Climb = new() { Seed = 1, Stop = Stop.After(iterations: 20_000) };

    [Fact]
    public void First_improvement_moves_to_a_better_neighbour()
    {
        var problem = new FixedNeighbour { Proposal = 3.0 };
        var state = 10.0;
        var result = HillClimbing.FirstImprovement(ref problem, ref state, Climb with { Stop = Stop.After(iterations: 1) });

        Assert.Equal(3.0, state);
        Assert.Equal(3.0, result.BestScore);
    }

    [Fact]
    public void First_improvement_rejects_a_worse_neighbour()
    {
        var problem = new FixedNeighbour { Proposal = 30.0 };
        var state = 10.0;
        var result = HillClimbing.FirstImprovement(ref problem, ref state, Climb with { Stop = Stop.After(iterations: 1) });

        Assert.Equal(10.0, state);
        Assert.Equal(10.0, result.BestScore);
    }

    [Fact]
    public void First_improvement_solves_the_lattice()
    {
        var problem = new Lattice(target: 5);
        var state = default(LatticeState);
        var result = HillClimbing.FirstImprovement(ref problem, ref state, Climb);

        Assert.Equal(0.0, result.BestScore);
        Assert.Equal(new[] { 5, 5, 5, 5 }, Values(state));
    }

    [Fact]
    public void Stochastic_only_moves_to_better_neighbours_and_solves_the_lattice()
    {
        var problem = new Lattice(target: -6);
        var state = default(LatticeState);
        var observer = CountingObserver<LatticeState>.Create();
        var result = HillClimbing.Stochastic(ref problem, ref state, Climb, ref observer);

        Assert.Equal(0.0, result.BestScore);
        Assert.True(observer.ScoresStrictlyImproved);
        Assert.Equal(result.Iterations * 8 + 1, result.Evaluations);
    }

    [Fact]
    public void Stochastic_prefers_larger_improvements()
    {
        // From 0, neighbours alternate between scores -1 and -9 (both better). With weighting by
        // improvement, -9 should be picked about 90% of the time.
        var picks9 = 0;
        const int Trials = 2_000;
        for (ulong seed = 0; seed < Trials; seed++)
        {
            var problem = new KnownNeighbourhood { Scores = new[] { -1.0, -9.0 } };
            var state = 0.0;
            HillClimbing.Stochastic(ref problem, ref state, new ClimbOptions { Seed = seed, StochasticSamples = 2, Stop = Stop.After(iterations: 1) });
            if (state == -9.0)
            {
                picks9++;
            }
        }

        // Expected share: 1/4 (both -9) + 1/2 × 9/10 (one of each) = 0.70.
        Assert.InRange(picks9 / (double)Trials, 0.66, 0.74);
    }

    [Fact]
    public void Steepest_ascent_evaluates_every_neighbour_and_moves_to_the_best()
    {
        var problem = new KnownNeighbourhood { Scores = new[] { 4.0, 2.0, -3.0, 1.0, 0.5 } };
        var state = 10.0;
        var result = HillClimbing.SteepestAscent(ref problem, ref state, new ClimbOptions { Stop = Stop.After(iterations: 1) });

        Assert.Equal(-3.0, state);
        Assert.Equal(1 + 5, result.Evaluations);
        Assert.Equal(1, result.Iterations);
    }

    [Fact]
    public void Steepest_ascent_stops_at_a_local_optimum()
    {
        var problem = new Lattice(target: 3);
        var state = default(LatticeState);
        var result = HillClimbing.SteepestAscent(ref problem, ref state, new ClimbOptions());

        Assert.Equal(StopReason.LocalOptimum, result.StopReason);
        Assert.Equal(0.0, result.BestScore);
        Assert.Equal(12 + 1, result.Iterations); // 12 improving steps, then one that finds none
    }

    [Fact]
    public void Random_restart_returns_the_best_across_all_restarts()
    {
        var problem = new ScriptedStarts { Starts = new[] { 9.0, 4.0, 7.0, 2.0, 8.0 } };
        var state = 0.0;
        var result = HillClimbing.RandomRestart(ref problem, ref state, new RestartOptions
        {
            Restarts = 5,
            RestartStop = Stop.After(iterations: 10),
        });

        Assert.Equal(2.0, result.BestScore);
        Assert.Equal(2.0, state);
        Assert.Equal(5, result.RestartsCompleted);
        Assert.Equal(StopReason.RestartsCompleted, result.StopReason);
    }

    [Fact]
    public void Random_restart_steepest_ascent_solves_the_lattice()
    {
        var problem = new Lattice(target: 0, range: 20);
        var state = default(LatticeState);
        var result = HillClimbing.RandomRestartSteepestAscent(ref problem, ref state, new RestartOptions { Seed = 3, Restarts = 4 });

        Assert.Equal(0.0, result.BestScore);
        Assert.Equal(4, result.RestartsCompleted);
    }

    [Fact]
    public void Random_restart_overall_target_stops_every_restart()
    {
        var problem = new ScriptedStarts { Starts = new[] { 9.0, 4.0, 1.0, 2.0, 8.0 } };
        var state = 0.0;
        var result = HillClimbing.RandomRestart(ref problem, ref state, new RestartOptions
        {
            Restarts = 5,
            Stop = Stop.AtScore(1.0),
            RestartStop = Stop.After(iterations: 10),
        });

        Assert.Equal(StopReason.TargetScore, result.StopReason);
        Assert.Equal(3, result.RestartsCompleted);
    }

    [Theory]
    [InlineData(0.5)]
    [InlineData(2.0)]
    [InlineData(5.0)]
    public void Annealing_accepts_worse_moves_with_probability_exp_minus_delta_over_t(double temperature)
    {
        var rates = new List<double>();
        var problem = new AlwaysWorse();
        var state = 0L;
        var cooling = new RecordingCooling(rates);
        var options = new AnnealingOptions
        {
            InitialTemperature = temperature,
            Seed = 11,
            BatchSize = 1_000,
            Stop = Stop.After(iterations: 200_000),
        };

        SimulatedAnnealing.Run(ref problem, ref state, cooling, options);

        var observed = rates.Average();
        Assert.Equal(Math.Exp(-1.0 / temperature), observed, tolerance: 0.005);
    }

    [Fact]
    public void Annealing_always_accepts_improvements()
    {
        var problem = new FixedNeighbour { Proposal = -5.0 };
        var state = 0.0;
        var result = SimulatedAnnealing.Run(ref problem, ref state, new RecordingCooling(), new AnnealingOptions { InitialTemperature = 1e-12, Stop = Stop.After(iterations: 1) });
        Assert.Equal(-5.0, result.BestScore);
        Assert.Equal(-5.0, state);
    }

    [Fact]
    public void Annealing_solves_the_lattice_and_keeps_the_best_state()
    {
        var problem = new Lattice(target: 7);
        var state = default(LatticeState);
        var cooling = new GeometricCooling(0.95);
        var options = new AnnealingOptions
        {
            InitialTemperature = 5.0,
            Seed = 42,
            Stop = Stop.After(iterations: 50_000),
        };

        var result = SimulatedAnnealing.Run(ref problem, ref state, cooling, options);

        Assert.Equal(0.0, result.BestScore);
        Assert.Equal(result.BestScore, problem.Evaluate(in state));
    }

    [Fact]
    public void Maximising_treats_higher_scores_as_better()
    {
        var problem = new OneMax(32);
        var state = problem.NewState();
        var result = HillClimbing.FirstImprovement(ref problem, ref state, Climb with { Objective = Objective.Maximise });

        Assert.Equal(32.0, result.BestScore);
        Assert.All(state.Values, Assert.True);

        var minProblem = new OneMax(32);
        var minState = minProblem.NewState();
        Array.Fill(minState.Values, true);
        var minResult = HillClimbing.FirstImprovement(ref minProblem, ref minState, Climb);
        Assert.Equal(0.0, minResult.BestScore);
    }

    [Fact]
    public void Maximising_annealing_target_is_reached_from_below()
    {
        var problem = new OneMax(16);
        var state = problem.NewState();
        var cooling = new GeometricCooling(0.9);
        var options = new AnnealingOptions
        {
            InitialTemperature = 1.0,
            Objective = Objective.Maximise,
            Stop = Stop.After(iterations: 1_000_000, targetScore: 16),
        };

        var result = SimulatedAnnealing.Run(ref problem, ref state, cooling, options);
        Assert.Equal(StopReason.TargetScore, result.StopReason);
        Assert.Equal(16.0, result.BestScore);
    }

    [Fact]
    public void Observer_counts_are_visible_to_the_caller()
    {
        var problem = new Lattice(target: 9);
        var state = default(LatticeState);
        var observer = CountingObserver<LatticeState>.Create();
        HillClimbing.FirstImprovement(ref problem, ref state, Climb with { BatchSize = 100 }, ref observer);

        Assert.Equal(36, observer.Improvements); // distance 9 on each of 4 axes, one unit per improvement
        Assert.Equal(200, observer.Batches);
        Assert.True(observer.ScoresStrictlyImproved);
    }

    [Fact]
    public void Annealing_observer_sees_improvements_and_batches()
    {
        var problem = new Lattice(target: 9);
        var state = default(LatticeState);
        var observer = CountingObserver<LatticeState>.Create();
        var cooling = new GeometricCooling(0.9);
        var options = new AnnealingOptions { InitialTemperature = 1.0, BatchSize = 50, Stop = Stop.After(iterations: 10_000) };
        SimulatedAnnealing.Run(ref problem, ref state, cooling, options, ref observer);

        Assert.True(observer.Improvements > 0);
        Assert.Equal(200, observer.Batches);
        Assert.True(observer.ScoresStrictlyImproved);
        Assert.InRange(observer.MinAcceptance, 0.0, 1.0);
        Assert.InRange(observer.MaxAcceptance, 0.0, 1.0);
    }

    [Fact]
    public void Best_state_is_returned_through_the_ref_and_not_held_by_the_result()
    {
        Assert.DoesNotContain(typeof(SearchResult).GetProperties(), p => p.PropertyType == typeof(LatticeState) || p.PropertyType.IsGenericParameter);
        Assert.False(typeof(SearchResult).IsGenericType);
        Assert.True(typeof(SearchResult).IsValueType);

        var problem = new Lattice(target: 2);
        var state = default(LatticeState);
        var result = HillClimbing.FirstImprovement(ref problem, ref state, Climb);
        Assert.Equal(result.BestScore, problem.Evaluate(in state));
    }

    [Fact]
    public void Supplied_rng_is_used_and_advanced()
    {
        var problem = new Lattice(target: 4);
        var a = default(LatticeState);
        var rng = new Rng(5);
        var observer = default(NullObserver<LatticeState>);
        HillClimbing.FirstImprovement(ref problem, ref a, Climb, ref rng, ref observer);

        Assert.NotEqual(new Rng(5).NextUInt64(), rng.NextUInt64());
    }

    [Fact]
    public void Unseeded_rng_is_rejected()
    {
        var problem = new Lattice(target: 4);
        var a = default(LatticeState);
        var rng = default(Rng);
        var observer = default(NullObserver<LatticeState>);
        Assert.Throws<ArgumentException>(() => HillClimbing.FirstImprovement(ref problem, ref a, Climb, ref rng, ref observer));
    }

    [Fact]
    public void Annealing_with_cancellation_uses_the_token()
    {
        using var cts = new CancellationTokenSource();
        cts.Cancel();
        var problem = new Lattice(target: 4);
        var state = default(LatticeState);
        var result = SimulatedAnnealing.Run(ref problem, ref state, new GeometricCooling(0.9), new AnnealingOptions { InitialTemperature = 1, Stop = Stop.When(cts.Token) });
        Assert.Equal(StopReason.Cancelled, result.StopReason);
    }

    internal static int[] Values(in LatticeState s) => new[] { s.X[0], s.X[1], s.X[2], s.X[3] };
}
