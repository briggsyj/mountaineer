// Copyright (C) 2026 Mountaineer contributors
// SPDX-License-Identifier: LGPL-3.0-only

using System;
using System.Linq;
using Xunit;

namespace Mountaineer.Tests;

/// <summary>
/// Spec: default cooling, estimated initial temperature, delta evaluation and option validation
/// (OpenSpec change improve-api-usability).
/// </summary>
public class UsabilityTests
{
    private static double[] Weights(int n) => Enumerable.Range(1, n).Select(i => (double)(i % 7) + 1).ToArray();

    [Fact]
    public void Annealing_needs_no_schedule_or_temperature()
    {
        var problem = new Lattice(target: 7);
        var state = default(LatticeState);
        var result = SimulatedAnnealing.Run(ref problem, ref state, new AnnealingOptions
        {
            Seed = 42,
            Stop = Stop.After(iterations: 50_000, targetScore: 0),
        });

        Assert.Equal(StopReason.TargetScore, result.StopReason);
        Assert.Equal(0.0, problem.Evaluate(in state));
    }

    private struct Distance : IProblem<int>
    {
        public readonly double Evaluate(in int x) => Math.Abs(x - 137);

        public readonly void Neighbour(in int current, ref int candidate, ref Rng rng) => candidate = current + rng.NextInt(-3, 4);

        public readonly void Copy(in int source, ref int destination) => destination = source;
    }

    // Keeps the README's first example honest.
    [Fact]
    public void Readme_quick_start_reaches_its_target()
    {
        var problem = new Distance();
        var best = 0;
        var result = SimulatedAnnealing.Run(ref problem, ref best, new AnnealingOptions
        {
            Seed = 42,
            Stop = Stop.After(iterations: 100_000, targetScore: 0),
        });

        Assert.Equal(137, best);
        Assert.Equal(StopReason.TargetScore, result.StopReason);
    }

    [Fact]
    public void Estimated_temperature_accepts_the_requested_share_of_worsening_moves()
    {
        // Every move is worse by exactly 1, so T0 = -1 / ln(0.5) and the first batch accepts about half.
        var problem = new AlwaysWorse();
        var state = 0L;
        var observer = CountingObserver<long>.Create();
        SimulatedAnnealing.Run(ref problem, ref state, new RecordingCooling(), new AnnealingOptions
        {
            Seed = 1,
            BatchSize = 10_000,
            InitialAcceptance = 0.5,
            Stop = Stop.After(iterations: 10_000),
        }, ref observer);

        Assert.Equal(-1.0 / Math.Log(0.5), observer.LastTemperature, 12);
        Assert.InRange(observer.MaxAcceptance, 0.47, 0.53);
    }

    [Fact]
    public void Temperature_estimate_is_counted_as_evaluations_not_iterations()
    {
        var problem = new Lattice(target: 1_000);
        var state = default(LatticeState);
        var options = new AnnealingOptions { Seed = 3, BatchSize = 64, Stop = Stop.After(iterations: 1_000) };

        var estimated = SimulatedAnnealing.Run(ref problem, ref state, options);
        state = default;
        var explicitT0 = SimulatedAnnealing.Run(ref problem, ref state, options with { InitialTemperature = 1.0 });

        Assert.Equal(1_000, estimated.Iterations);
        Assert.Equal(explicitT0.Evaluations + 64, estimated.Evaluations);
    }

    [Fact]
    public void Default_schedule_spreads_cooling_over_the_iteration_budget()
    {
        var problem = new AlwaysWorse();
        var state = 0L;
        var observer = CountingObserver<long>.Create();
        SimulatedAnnealing.Run(ref problem, ref state, new AnnealingOptions
        {
            Seed = 1,
            InitialTemperature = 10.0,
            Stop = Stop.After(iterations: 100_000),
        }, ref observer);

        // GeometricCooling.Over ends at 1/1000 of the initial temperature.
        Assert.Equal(0.01, observer.LastTemperature, 9);
    }

    [Fact]
    public void Incremental_annealing_follows_the_same_path_as_full_evaluation_when_deltas_are_exact()
    {
        var weights = Weights(48);
        var options = new AnnealingOptions { Seed = 9, Objective = Objective.Maximise, Stop = Stop.After(iterations: 20_000) };

        var full = new IncrementalOneMax(weights);
        var fullState = full.NewState();
        var a = SimulatedAnnealing.Run(ref full, ref fullState, options);

        var incremental = new IncrementalOneMax(weights);
        var incrementalState = incremental.NewState();
        var b = SimulatedAnnealing.RunIncremental(ref incremental, ref incrementalState, options);

        Assert.Equal(a.BestScore, b.BestScore);
        Assert.Equal(a.Iterations, b.Iterations);
        Assert.Equal(fullState.Values, incrementalState.Values);
        Assert.Equal(weights.Sum(), b.BestScore);
    }

    [Fact]
    public void Incremental_best_score_is_an_exact_evaluation_despite_rounding()
    {
        // Weights like 0.1 do not sum exactly in binary, so a running total would drift.
        var weights = Enumerable.Range(0, 64).Select(i => 0.1 + (i * 0.01)).ToArray();
        var problem = new IncrementalOneMax(weights);
        var state = problem.NewState();
        var result = SimulatedAnnealing.RunIncremental(ref problem, ref state, new AnnealingOptions
        {
            Seed = 4,
            Objective = Objective.Maximise,
            Stop = Stop.After(iterations: 200_000),
        });

        Assert.Equal(problem.Evaluate(in state), result.BestScore);
        Assert.True(problem.ApplyCalls > 0);
    }

    [Fact]
    public void Incremental_annealing_reaches_a_target_and_respects_objective()
    {
        var weights = Weights(32);
        var problem = new IncrementalOneMax(weights);
        var state = problem.NewState();
        var result = SimulatedAnnealing.RunIncremental(ref problem, ref state, new GeometricCooling(0.95), new AnnealingOptions
        {
            Seed = 2,
            Objective = Objective.Maximise,
            Stop = Stop.After(iterations: 1_000_000, targetScore: weights.Sum()),
        });

        Assert.Equal(StopReason.TargetScore, result.StopReason);
        Assert.Equal(Objective.Maximise, result.Objective);
        Assert.All(state.Values, Assert.True);
    }

    [Fact]
    public void A_target_score_alone_is_rejected_because_it_may_never_stop()
    {
        var problem = new Lattice(target: 3);
        var state = default(LatticeState);
        var ex = Assert.Throws<ArgumentException>(() =>
            SimulatedAnnealing.Run(ref problem, ref state, new AnnealingOptions { Stop = Stop.AtScore(0) }));
        Assert.Contains("never", ex.Message, StringComparison.Ordinal);
        Assert.Throws<ArgumentException>(() =>
            HillClimbing.FirstImprovement(ref problem, ref state, new ClimbOptions { Stop = Stop.AtScore(0) }));
    }

    [Fact]
    public void Negative_numeric_options_are_rejected_rather_than_defaulted()
    {
        var problem = new Lattice(target: 3);
        var state = default(LatticeState);
        var stop = Stop.After(iterations: 10);
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            SimulatedAnnealing.Run(ref problem, ref state, new AnnealingOptions { BatchSize = -1, Stop = stop }));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            SimulatedAnnealing.Run(ref problem, ref state, new AnnealingOptions { InitialAcceptance = 1.0, Stop = stop }));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            HillClimbing.Stochastic(ref problem, ref state, new ClimbOptions { StochasticSamples = -2, Stop = stop }));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            HillClimbing.RandomRestart(ref problem, ref state, new RestartOptions { Restarts = -1, RestartStop = stop }));
    }

    [Fact]
    public void Parameterless_adaptive_cooling_uses_its_defaults()
    {
        var cooling = new AdaptiveCooling();
        Assert.Equal(0.44, cooling.TargetAcceptance);
        Assert.Equal(1.0, cooling.Gain);
    }
}
