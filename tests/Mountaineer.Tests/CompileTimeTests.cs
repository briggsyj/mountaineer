// Copyright (C) 2026 Mountaineer contributors
// SPDX-License-Identifier: LGPL-3.0-only

using Xunit;

namespace Mountaineer.Tests;

/// <summary>Spec: value-type plug-ins, compile-time capability checks, problem contract.</summary>
public class CompileTimeTests
{
    private static void AssertCompiles(string body)
    {
        var errors = CompileHelper.ErrorIds(CompileHelper.Prelude + body);
        Assert.Empty(errors);
    }

    private static void AssertFails(string body)
    {
        var errors = CompileHelper.ErrorIds(CompileHelper.Prelude + body);
        Assert.NotEmpty(errors);
        Assert.Contains(errors, id => id is "CS0452" or "CS0453" or "CS0315" or "CS0311" or "CS0310" or "CS0411");
    }

    [Fact]
    public void Baseline_snippet_compiles()
    {
        AssertCompiles("""
            public static class T
            {
                public static void Go()
                {
                    var p = new P(); var s = new S();
                    HillClimbing.FirstImprovement(ref p, ref s, new ClimbOptions { Stop = Stop.After(iterations: 10) });
                }
            }
            """);
    }

    [Fact]
    public void Class_problem_fails_to_compile()
    {
        AssertFails("""
            public sealed class CP : IProblem<S>
            {
                public double Evaluate(in S s) => s.V;
                public void Neighbour(in S c, ref S n, ref Rng r) => n.V = c.V + 1;
                public void Copy(in S s, ref S d) => d = s;
            }
            public static class T
            {
                public static void Go()
                {
                    var p = new CP(); var s = new S();
                    HillClimbing.FirstImprovement(ref p, ref s, new ClimbOptions { Stop = Stop.After(iterations: 10) });
                }
            }
            """);
    }

    [Fact]
    public void Class_state_fails_to_compile()
    {
        AssertFails("""
            public sealed class CS { }
            public struct CSP : IProblem<CS>
            {
                public double Evaluate(in CS s) => 0;
                public void Neighbour(in CS c, ref CS n, ref Rng r) { }
                public void Copy(in CS s, ref CS d) { }
            }
            """);
    }

    [Fact]
    public void Class_cooling_schedule_fails_to_compile()
    {
        AssertFails("""
            public sealed class CC : ICoolingSchedule
            {
                public double Next(in CoolingStep step) => step.Temperature;
            }
            public static class T
            {
                public static void Go()
                {
                    var p = new P(); var s = new S();
                    SimulatedAnnealing.Run(ref p, ref s, new CC(), new AnnealingOptions { Stop = Stop.After(iterations: 10) });
                }
            }
            """);
    }

    [Fact]
    public void Incremental_annealing_without_delta_evaluation_fails_to_compile()
    {
        AssertFails("""
            public static class T
            {
                public static void Go()
                {
                    var p = new P(); var s = new S();
                    SimulatedAnnealing.RunIncremental(ref p, ref s, new AnnealingOptions { Stop = Stop.After(iterations: 10) });
                }
            }
            """);
    }

    [Fact]
    public void Class_observer_fails_to_compile()
    {
        AssertFails("""
            public sealed class CO : ISearchObserver<S>
            {
                public void OnImproved(in S b, double s, long i) { }
                public void OnBatch(in SearchProgress p) { }
            }
            public static class T
            {
                public static void Go()
                {
                    var p = new P(); var s = new S(); var o = new CO();
                    HillClimbing.FirstImprovement(ref p, ref s, new ClimbOptions { Stop = Stop.After(iterations: 10) }, ref o);
                }
            }
            """);
    }

    [Fact]
    public void Steepest_ascent_without_enumerable_neighbourhood_fails_to_compile()
    {
        AssertFails("""
            public static class T
            {
                public static void Go()
                {
                    var p = new P(); var s = new S();
                    HillClimbing.SteepestAscent(ref p, ref s, new ClimbOptions());
                }
            }
            """);
    }

    [Fact]
    public void Random_restart_without_randomisation_fails_to_compile()
    {
        AssertFails("""
            public static class T
            {
                public static void Go()
                {
                    var p = new EP(); var s = new S();
                    HillClimbing.RandomRestart(ref p, ref s, new RestartOptions { RestartStop = Stop.After(iterations: 10) });
                }
            }
            """);
    }

    [Fact]
    public void Minimal_problem_is_accepted_by_first_improvement_stochastic_and_annealing()
    {
        AssertCompiles("""
            public static class T
            {
                public static void Go()
                {
                    var p = new P(); var s = new S();
                    var o = new ClimbOptions { Stop = Stop.After(iterations: 10) };
                    HillClimbing.FirstImprovement(ref p, ref s, o);
                    HillClimbing.Stochastic(ref p, ref s, o);
                    SimulatedAnnealing.Run(ref p, ref s, new AnnealingOptions { Stop = Stop.After(iterations: 10) });
                }
            }
            """);
    }
}
