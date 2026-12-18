// Copyright (C) 2026 Mountaineer contributors
// SPDX-License-Identifier: LGPL-3.0-only

using System;
using Xunit;

namespace Mountaineer.Tests;

/// <summary>Spec: zero allocation per iteration, no indirection on the hot path, minimal copying.</summary>
[Collection("Allocation")] // GC.GetAllocatedBytesForCurrentThread is per thread, so parallel tests elsewhere cannot skew it
public class AllocationAndCopyTests
{
    private const long Million = 1_000_000;

    public static TheoryData<string> Algorithms => new() { "first", "stochastic", "steepest", "restart", "restart-steepest", "annealing" };

    /// <summary>Runs an algorithm on an inline-state problem; every byte allocated would be per-iteration cost (or boxing).</summary>
    private static SearchResult RunInline(string algorithm, long iterations)
    {
        // A distant target keeps steepest ascent climbing for well over a million steps.
        var problem = new Lattice(target: 400_000, range: 10);
        var state = default(LatticeState);
        var climb = new ClimbOptions { Seed = 1, Stop = Stop.After(iterations: iterations) };
        var restart = new RestartOptions { Seed = 1, Restarts = 4, RestartStop = Stop.After(iterations: iterations / 4) };
        return algorithm switch
        {
            "first" => HillClimbing.FirstImprovement(ref problem, ref state, climb),
            "stochastic" => HillClimbing.Stochastic(ref problem, ref state, climb),
            "steepest" => HillClimbing.SteepestAscent(ref problem, ref state, climb),
            "restart" => HillClimbing.RandomRestart(ref problem, ref state, restart),
            "restart-steepest" => HillClimbing.RandomRestartSteepestAscent(ref problem, ref state, restart),
            _ => SimulatedAnnealing.Run(ref problem, ref state, new AdaptiveCooling(), new AnnealingOptions
            {
                InitialTemperature = 2.0,
                Seed = 1,
                Stop = Stop.After(iterations: iterations),
            }),
        };
    }

    [Theory]
    [MemberData(nameof(Algorithms))]
    public void Inline_state_run_of_a_million_iterations_allocates_nothing(string algorithm)
    {
        // Warm up with the same run: on-stack replacement and tier-up of the hot loop can allocate
        // once on first execution (runtime start-up cost, not per-iteration cost).
        RunInline(algorithm, Million);

        var before = GC.GetAllocatedBytesForCurrentThread();
        var result = RunInline(algorithm, Million);
        var allocated = GC.GetAllocatedBytesForCurrentThread() - before;

        Assert.Equal(Million, result.Iterations);
        Assert.Equal(0, allocated);
    }

    [Theory]
    [MemberData(nameof(Algorithms))]
    public void Buffer_state_allocates_nothing_after_start_up(string algorithm)
    {
        var observer = CountingObserver<Bits>.Create(Objective.Maximise);
        var climb = new ClimbOptions { Seed = 1, Objective = Objective.Maximise, BatchSize = 1_000, Stop = Stop.After(iterations: Million) };
        var restart = new RestartOptions { Seed = 1, Objective = Objective.Maximise, Restarts = 4, BatchSize = 1_000, RestartStop = Stop.After(iterations: Million / 4) };

        // Two passes: the first warms up the JIT (on-stack replacement can allocate once on first
        // execution); only the second is measured.
        for (var pass = 0; pass < 2; pass++)
        {
            var problem = new OneMax(64);
            var state = problem.NewState();
            observer = CountingObserver<Bits>.Create(Objective.Maximise);
            switch (algorithm)
            {
                case "first": HillClimbing.FirstImprovement(ref problem, ref state, climb, ref observer); break;
                case "stochastic": HillClimbing.Stochastic(ref problem, ref state, climb, ref observer); break;
                case "steepest":
                    // Steepest ascent stops at the optimum quickly; restart it until a million iterations ran.
                    for (long run = 0; run < Million / 64; run++)
                    {
                        Array.Clear(state.Values);
                        HillClimbing.SteepestAscent(ref problem, ref state, climb with { BatchSize = 1 }, ref observer);
                    }

                    break;
                case "restart": HillClimbing.RandomRestart(ref problem, ref state, restart, ref observer); break;
                case "restart-steepest": HillClimbing.RandomRestartSteepestAscent(ref problem, ref state, restart with { Restarts = 30_000, BatchSize = 1 }, ref observer); break;
                default:
                    SimulatedAnnealing.Run(ref problem, ref state, new LogarithmicCooling(1.0), new AnnealingOptions
                    {
                        InitialTemperature = 1.0,
                        Seed = 1,
                        Objective = Objective.Maximise,
                        BatchSize = 1_000,
                        Stop = Stop.After(iterations: Million),
                    }, ref observer);
                    break;
            }
        }

        Assert.True(observer.Batches > 100);
        if (algorithm == "steepest")
        {
            // Each separate run allocates its working states at start-up, so only the observer total is checked
            // for that run; the per-run check is covered by restart-steepest.
            return;
        }

        Assert.Equal(0, observer.LastBatchBytes - observer.FirstBatchBytes);
    }

    [Fact]
    public void Incremental_annealing_allocates_nothing_after_start_up()
    {
        var weights = new double[64];
        Array.Fill(weights, 1.0);
        var observer = CountingObserver<Bits>.Create(Objective.Maximise);

        // Two passes, as above: only the second, JIT-warm pass is measured.
        for (var pass = 0; pass < 2; pass++)
        {
            var problem = new IncrementalOneMax(weights);
            var state = problem.NewState();
            observer = CountingObserver<Bits>.Create(Objective.Maximise);
            var result = SimulatedAnnealing.RunIncremental(ref problem, ref state, new AdaptiveCooling(), new AnnealingOptions
            {
                Seed = 1,
                Objective = Objective.Maximise,
                BatchSize = 1_000,
                Stop = Stop.After(iterations: Million),
            }, ref observer);
            Assert.Equal(Million, result.Iterations);
        }

        Assert.True(observer.Batches > 100);
        Assert.Equal(0, observer.LastBatchBytes - observer.FirstBatchBytes);
    }

    [Fact]
    public void Problem_is_passed_by_reference_not_copied()
    {
        var problem = new MinimalProblem();
        var state = 100;
        var result = HillClimbing.FirstImprovement(ref problem, ref state, new ClimbOptions { Stop = Stop.After(iterations: 500) });

        // The problem counts evaluations in its own field; the caller's variable sees every one.
        Assert.Equal(result.Evaluations, problem.Evaluations);

        problem.Evaluations = 0;
        result = SimulatedAnnealing.Run(ref problem, ref state, new GeometricCooling(0.9), new AnnealingOptions { InitialTemperature = 1, Stop = Stop.After(iterations: 500) });
        Assert.Equal(result.Evaluations, problem.Evaluations);
    }

    [Fact]
    public void New_best_is_copied_into_the_existing_buffer()
    {
        var problem = new OneMax(64);
        var state = problem.NewState();
        var callerBuffer = state.Values;
        var observer = CountingObserver<Bits>.Create(Objective.Maximise);

        SimulatedAnnealing.Run(ref problem, ref state, new GeometricCooling(0.95), new AnnealingOptions
        {
            InitialTemperature = 0.5,
            Objective = Objective.Maximise,
            Stop = Stop.After(iterations: 50_000),
        }, ref observer);

        Assert.Same(callerBuffer, state.Values);
        Assert.All(state.Values, Assert.True);

        // Two working states at start-up, then the best is saved lazily: at most one copy per new best
        // (only when the walk is about to leave a best) plus one final copy.
        Assert.True(problem.CopyCalls <= 3 + observer.Improvements, $"{problem.CopyCalls} copies for {observer.Improvements} improvements");
    }

    [Fact]
    public void Hill_climbing_copies_only_at_start_up_and_once_at_the_end()
    {
        var problem = new OneMax(64);
        var state = problem.NewState();
        var callerBuffer = state.Values;
        HillClimbing.FirstImprovement(ref problem, ref state, new ClimbOptions { Objective = Objective.Maximise, Stop = Stop.After(iterations: 20_000) });

        Assert.Same(callerBuffer, state.Values);
        Assert.Equal(3, problem.CopyCalls);
    }
}
