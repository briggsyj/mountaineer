// Copyright (C) 2026 Mountaineer contributors
// SPDX-License-Identifier: LGPL-3.0-only

using System;
using Xunit;

namespace Mountaineer.Tests;

/// <summary>The lattice problem as a type: data-free, everything fixed at compile time.</summary>
public struct StaticLattice : IStaticEnumerableNeighbourhood<LatticeState>, IStaticRandomisable<LatticeState>
{
    public const int Target = 25;
    public const int Range = 40;

    private static Lattice Logic => new(Target, Range);

    public static double Evaluate(in LatticeState state) => Logic.Evaluate(in state);

    public static void Neighbour(in LatticeState current, ref LatticeState candidate, ref Rng rng) => Logic.Neighbour(in current, ref candidate, ref rng);

    public static void Copy(in LatticeState source, ref LatticeState destination) => destination = source;

    public static int NeighbourCount(in LatticeState current) => Logic.NeighbourCount(in current);

    public static void Neighbour(in LatticeState current, int index, ref LatticeState candidate) => Logic.Neighbour(in current, index, ref candidate);

    public static void Randomise(ref LatticeState state, ref Rng rng) => Logic.Randomise(ref state, ref rng);
}

/// <summary>Spec (change add-static-problem-api): static problem contracts, one algorithm for both APIs, core guarantees.</summary>
[Collection("Allocation")]
public class StaticApiTests
{
    public static TheoryData<string> Algorithms => new() { "first", "stochastic", "steepest", "restart", "restart-steepest", "annealing" };

    private static readonly ClimbOptions Climb = new() { Seed = 77, Stop = Stop.After(iterations: 3_000) };
    private static readonly RestartOptions Restart = new() { Seed = 77, Restarts = 5, RestartStop = Stop.After(iterations: 400) };
    private static readonly AdaptiveCooling AnnealCooling = new AdaptiveCooling(0.3);

    private static readonly AnnealingOptions Anneal = new AnnealingOptions
    {
        InitialTemperature = 3.0,
        Seed = 77,
        Stop = Stop.After(iterations: 3_000),
    };

    private static SearchResult RunStatic(string algorithm, ref LatticeState state, ClimbOptions climb, RestartOptions restart, AnnealingOptions anneal) => algorithm switch
    {
        "first" => HillClimbing.FirstImprovement<StaticLattice, LatticeState>(ref state, climb),
        "stochastic" => HillClimbing.Stochastic<StaticLattice, LatticeState>(ref state, climb),
        "steepest" => HillClimbing.SteepestAscent<StaticLattice, LatticeState>(ref state, climb),
        "restart" => HillClimbing.RandomRestart<StaticLattice, LatticeState>(ref state, restart),
        "restart-steepest" => HillClimbing.RandomRestartSteepestAscent<StaticLattice, LatticeState>(ref state, restart),
        _ => SimulatedAnnealing.Run<StaticLattice, LatticeState, AdaptiveCooling>(ref state, AnnealCooling, anneal),
    };

    private static SearchResult RunInstance(string algorithm, ref LatticeState state)
    {
        var problem = new Lattice(StaticLattice.Target, StaticLattice.Range);
        return algorithm switch
        {
            "first" => HillClimbing.FirstImprovement(ref problem, ref state, Climb),
            "stochastic" => HillClimbing.Stochastic(ref problem, ref state, Climb),
            "steepest" => HillClimbing.SteepestAscent(ref problem, ref state, Climb),
            "restart" => HillClimbing.RandomRestart(ref problem, ref state, Restart),
            "restart-steepest" => HillClimbing.RandomRestartSteepestAscent(ref problem, ref state, Restart),
            _ => SimulatedAnnealing.Run(ref problem, ref state, AnnealCooling, Anneal),
        };
    }

    [Theory]
    [MemberData(nameof(Algorithms))]
    public void Static_and_instance_apis_give_the_same_result(string algorithm)
    {
        var staticState = default(LatticeState);
        var instanceState = default(LatticeState);

        var s = RunStatic(algorithm, ref staticState, Climb, Restart, Anneal);
        var i = RunInstance(algorithm, ref instanceState);

        Assert.Equal(i.BestScore, s.BestScore);
        Assert.Equal(i.Iterations, s.Iterations);
        Assert.Equal(i.Evaluations, s.Evaluations);
        Assert.Equal(i.StopReason, s.StopReason);
        Assert.Equal(i.RestartsCompleted, s.RestartsCompleted);
        Assert.Equal(AlgorithmTests.Values(instanceState), AlgorithmTests.Values(staticState));
    }

    [Fact]
    public void Static_overloads_accept_observers_and_rngs()
    {
        var state = default(LatticeState);
        var observer = CountingObserver<LatticeState>.Create();
        var rng = new Rng(5);
        HillClimbing.FirstImprovement<StaticLattice, LatticeState, CountingObserver<LatticeState>>(ref state, Climb, ref rng, ref observer);
        Assert.True(observer.Improvements > 0);

        var annealingObserver = CountingObserver<LatticeState>.Create();
        SimulatedAnnealing.Run<StaticLattice, LatticeState, AdaptiveCooling, CountingObserver<LatticeState>>(ref state, AnnealCooling, Anneal, ref annealingObserver);
        Assert.True(annealingObserver.Batches > 0);
    }

    [Theory]
    [MemberData(nameof(Algorithms))]
    public void Static_run_of_a_million_iterations_allocates_nothing(string algorithm)
    {
        var climb = Climb with { Stop = Stop.After(iterations: 1_000_000) };
        var restart = Restart with { Restarts = 4, RestartStop = Stop.After(iterations: 250_000) };
        var anneal = Anneal with { Stop = Stop.After(iterations: 1_000_000) };

        // StaticLattice's target is 25, so steepest ascent would stop early; that variant is still
        // checked for allocation over the iterations it does run.
        // Warm up with the same run: on-stack replacement and tier-up of the hot loop can allocate
        // once on first execution (runtime start-up cost, not per-iteration cost).
        var warm = default(LatticeState);
        RunStatic(algorithm, ref warm, climb, restart, anneal);

        var state = default(LatticeState);
        var before = GC.GetAllocatedBytesForCurrentThread();
        var result = RunStatic(algorithm, ref state, climb, restart, anneal);
        var allocated = GC.GetAllocatedBytesForCurrentThread() - before;

        if (!algorithm.Contains("steepest"))
        {
            Assert.Equal(1_000_000, result.Iterations);
        }

        Assert.Equal(0, allocated);
    }

    [Fact]
    public void Steepest_ascent_with_a_static_problem_lacking_enumeration_fails_to_compile()
    {
        var errors = CompileHelper.ErrorIds(CompileHelper.Prelude + """
            public struct SP : IStaticProblem<S>
            {
                public static double Evaluate(in S s) => s.V;
                public static void Neighbour(in S c, ref S n, ref Rng r) => n.V = c.V + 1;
                public static void Copy(in S s, ref S d) => d = s;
            }
            public static class T
            {
                public static void Go()
                {
                    var s = new S();
                    HillClimbing.SteepestAscent<SP, S>(ref s, new ClimbOptions());
                }
            }
            """);
        Assert.Contains(errors, id => id is "CS0315" or "CS0311");
    }

    [Fact]
    public void Static_problem_must_be_a_value_type()
    {
        var errors = CompileHelper.ErrorIds(CompileHelper.Prelude + """
            public sealed class CSP : IStaticProblem<S>
            {
                public static double Evaluate(in S s) => s.V;
                public static void Neighbour(in S c, ref S n, ref Rng r) => n.V = c.V + 1;
                public static void Copy(in S s, ref S d) => d = s;
            }
            public static class T
            {
                public static void Go()
                {
                    var s = new S();
                    HillClimbing.FirstImprovement<CSP, S>(ref s, new ClimbOptions { Stop = Stop.After(iterations: 1) });
                }
            }
            """);
        Assert.Contains("CS0453", errors);
    }

    [Fact]
    public void Static_random_restart_without_randomisation_fails_to_compile()
    {
        var errors = CompileHelper.ErrorIds(CompileHelper.Prelude + """
            public struct SP : IStaticProblem<S>
            {
                public static double Evaluate(in S s) => s.V;
                public static void Neighbour(in S c, ref S n, ref Rng r) => n.V = c.V + 1;
                public static void Copy(in S s, ref S d) => d = s;
            }
            public static class T
            {
                public static void Go()
                {
                    var s = new S();
                    HillClimbing.RandomRestart<SP, S>(ref s, new RestartOptions { RestartStop = Stop.After(iterations: 1) });
                }
            }
            """);
        Assert.Contains(errors, id => id is "CS0315" or "CS0311");
    }
}
