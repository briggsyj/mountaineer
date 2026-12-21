// Copyright (C) 2026 Mountaineer contributors
// SPDX-License-Identifier: LGPL-3.0-only

using System;
using Xunit;

namespace Mountaineer.Tests;

/// <summary>Spec: repeatable runs, and the struct RNG.</summary>
public class RepeatabilityTests
{
    public static TheoryData<string> Algorithms => new() { "first", "stochastic", "steepest", "restart", "restart-steepest", "annealing" };

    private static (SearchResult Result, int[] State) RunOnce(string algorithm, ulong seed)
    {
        var problem = new Lattice(target: 25, range: 40);
        var state = default(LatticeState);
        var climb = new ClimbOptions { Seed = seed, Stop = Stop.After(iterations: 3_000) };
        var restart = new RestartOptions { Seed = seed, Restarts = 5, RestartStop = Stop.After(iterations: 400) };
        var result = algorithm switch
        {
            "first" => HillClimbing.FirstImprovement(ref problem, ref state, climb),
            "stochastic" => HillClimbing.Stochastic(ref problem, ref state, climb),
            "steepest" => HillClimbing.SteepestAscent(ref problem, ref state, climb),
            "restart" => HillClimbing.RandomRestart(ref problem, ref state, restart),
            "restart-steepest" => HillClimbing.RandomRestartSteepestAscent(ref problem, ref state, restart),
            _ => SimulatedAnnealing.Run(ref problem, ref state, new AdaptiveCooling(0.3, targetDecay: 0.99), new AnnealingOptions
            {
                InitialTemperature = 3.0,
                Seed = seed,
                Stop = Stop.After(iterations: 3_000),
            }),
        };
        return (result, AlgorithmTests.Values(state));
    }

    [Theory]
    [MemberData(nameof(Algorithms))]
    public void Same_seed_twice_gives_the_same_result(string algorithm)
    {
        var (first, firstState) = RunOnce(algorithm, 1234);
        var (second, secondState) = RunOnce(algorithm, 1234);

        Assert.Equal(first.BestScore, second.BestScore);
        Assert.Equal(first.Iterations, second.Iterations);
        Assert.Equal(first.Evaluations, second.Evaluations);
        Assert.Equal(first.StopReason, second.StopReason);
        Assert.Equal(firstState, secondState);
    }

    [Fact]
    public void Incremental_annealing_with_the_same_seed_twice_gives_the_same_result()
    {
        // Few enough iterations that the run has not converged, so a lost seed would show.
        (SearchResult, bool[]) RunIncremental(ulong seed)
        {
            var weights = new double[48];
            for (var i = 0; i < weights.Length; i++)
            {
                weights[i] = 1.0 + (i % 5);
            }

            var problem = new IncrementalOneMax(weights);
            var state = problem.NewState();
            var options = new AnnealingOptions
            {
                Seed = seed,
                Objective = Objective.Maximise,
                Stop = Stop.After(iterations: 300),
            };
            var result = SimulatedAnnealing.RunIncremental(ref problem, ref state, options);
            return (result, state.Values);
        }

        var (first, firstState) = RunIncremental(1234);
        var (second, secondState) = RunIncremental(1234);
        var (other, otherState) = RunIncremental(4321);

        Assert.Equal(first.BestScore, second.BestScore);
        Assert.Equal(first.Iterations, second.Iterations);
        Assert.Equal(first.Evaluations, second.Evaluations);
        Assert.Equal(first.StopReason, second.StopReason);
        Assert.Equal(firstState, secondState);
        Assert.NotEqual(firstState, otherState);
    }

    [Fact]
    public void Different_seeds_give_different_streams()
    {
        var a = new Rng(1);
        var b = new Rng(2);
        Assert.NotEqual(a.NextUInt64(), b.NextUInt64());
    }

    [Fact]
    public void Rng_stream_is_fixed_for_a_seed()
    {
        // Pinned values guard against accidental changes to the generator, which would break every
        // committed baseline and every "same seed, same result" promise across versions.
        var rng = new Rng(42);
        var values = new[] { rng.NextUInt64(), rng.NextUInt64(), rng.NextUInt64() };
        Assert.Equal(RngPins.Seed42, values);
    }

    [Fact]
    public void Rng_ranges_are_respected()
    {
        var rng = new Rng(7);
        var counts = new int[10];
        for (var i = 0; i < 100_000; i++)
        {
            var d = rng.NextDouble();
            Assert.InRange(d, 0.0, 0.9999999999999999);
            counts[rng.NextInt(10)]++;
            Assert.InRange(rng.NextInt(-3, 4), -3, 3);
        }

        Assert.All(counts, c => Assert.InRange(c, 9_500, 10_500));
        Assert.Equal(int.MinValue, new Rng(1).NextInt(int.MinValue, int.MinValue + 1));
        Assert.InRange(new Rng(1).NextInt(int.MinValue, int.MaxValue), int.MinValue, int.MaxValue - 1);
    }

    [Fact]
    public void Rng_rejects_bad_bounds()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new Rng(1).NextInt(0));
        Assert.Throws<ArgumentOutOfRangeException>(() => new Rng(1).NextInt(5, 5));
        Assert.False(default(Rng).IsInitialised);
        Assert.True(new Rng(0).IsInitialised);
    }
}
