// Copyright (C) 2026 Mountaineer contributors
// SPDX-License-Identifier: LGPL-3.0-only

using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Xunit;

namespace Mountaineer.Testing.Tests;

/// <summary>Spec: repeatable trials, seed sources, parallel execution, trial metrics.</summary>
public class RunnerTests
{
    private static TrialBuilder RealTrial() => Trial
        .Of(ctx =>
        {
            var problem = new Distance();
            var state = 0;
            return SimulatedAnnealing.Run(ref problem, ref state, AnnealingOptions.Create(new GeometricCooling(2.0, 0.95)) with
            {
                Seed = ctx.Seed,
                Stop = ctx.Stop,
            });
        })
        .Runs(40)
        .StopAfter(iterations: 400)
        .TargetScore(0);

    [Fact]
    public async Task Rerunning_a_trial_gives_identical_records()
    {
        var first = await RealTrial().RunAsync();
        var second = await RealTrial().RunAsync();

        Assert.Equal(
            first.Records.Select(r => (r.Seed, r.BestScore, r.Iterations, r.Evaluations, r.Succeeded)),
            second.Records.Select(r => (r.Seed, r.BestScore, r.Iterations, r.Evaluations, r.Succeeded)));
    }

    [Fact]
    public void Trial_passes_seed_and_stop_rule_to_each_run()
    {
        var seen = new System.Collections.Concurrent.ConcurrentBag<TrialContext>();
        Trial.Of(ctx => { seen.Add(ctx); return default; })
            .Seeds(SeedSource.Sequential(start: 10)).Runs(5).StopAfter(iterations: 77).TargetScore(3).Run();

        Assert.Equal(new ulong[] { 10, 11, 12, 13, 14 }, seen.Select(c => c.Seed).OrderBy(s => s));
        Assert.All(seen, c => Assert.Equal(77, c.Stop.MaxIterations));
        Assert.All(seen, c => Assert.Equal(3, c.Stop.TargetScore));
    }

    [Fact]
    public void Default_seeds_are_fixed_and_sequential_from_one()
    {
        var result = Trial.Of(Fake.Scores(s => s)).Runs(3).Run();
        Assert.Equal(new ulong[] { 1, 2, 3 }, result.Records.Select(r => r.Seed));
        Assert.False(result.Settings.Seeds.IsRandom);
    }

    [Fact]
    public void Fixed_seed_list_sets_the_runs()
    {
        var result = Trial.Of(Fake.Scores(s => s)).Seeds(SeedSource.Fixed(9, 4, 7)).Run();
        Assert.Equal(new ulong[] { 4, 7, 9 }, result.Records.Select(r => r.Seed));
        Assert.Throws<ArgumentException>(() => SeedSource.Fixed(1, 1));
        Assert.Throws<InvalidOperationException>(() => Trial.Of(Fake.Scores(s => s)).Seeds(SeedSource.Fixed(1, 2)).Runs(3).Run());
    }

    [Fact]
    public void Random_seeds_differ_between_trials()
    {
        var a = Trial.Of(Fake.Scores(s => 0)).Seeds(SeedSource.Random()).Runs(10).Run();
        var b = Trial.Of(Fake.Scores(s => 0)).Seeds(SeedSource.Random()).Runs(10).Run();
        Assert.NotEqual(a.Records.Select(r => r.Seed), b.Records.Select(r => r.Seed));
        Assert.Equal(10, a.Records.Select(r => r.Seed).Distinct().Count());
    }

    [Fact]
    public void Random_seeds_are_listed_when_an_assertion_fails()
    {
        var result = Trial.Of(Fake.Scores(s => 5.0)).Seeds(SeedSource.Random()).Runs(100).TargetScore(0).Run();
        var ex = Assert.Throws<TrialAssertionException>(() => result.Should().HaveSuccessRate(atLeast: 0.5));

        Assert.Contains("Random seeds used", ex.Message);
        Assert.All(result.Records, r => Assert.Contains(r.Seed.ToString(), ex.Message));
    }

    [Fact]
    public void Parallel_completion_order_does_not_change_the_metrics()
    {
        var order1 = new System.Collections.Concurrent.ConcurrentQueue<ulong>();
        var order2 = new System.Collections.Concurrent.ConcurrentQueue<ulong>();

        TrialResult Run(System.Collections.Concurrent.ConcurrentQueue<ulong> order, bool reverse, int parallelism) =>
            Trial.Of(ctx =>
                {
                    // Later seeds finish first in one trial and last in the other.
                    Thread.Sleep(reverse ? (int)(60 - ctx.Seed) : (int)ctx.Seed);
                    order.Enqueue(ctx.Seed);
                    return new SearchResult(ctx.Seed * 1.5, (long)ctx.Seed * 10, (long)ctx.Seed * 20, TimeSpan.Zero, StopReason.MaxIterations, 0);
                })
                .Runs(30).Parallelism(parallelism).TargetScore(20).Run();

        var a = Run(order1, reverse: false, parallelism: 8);
        var b = Run(order2, reverse: true, parallelism: 3);

        // Sleep-based ordering is only a nudge (timer resolution differs by OS), so completion order
        // is forced deterministically too: build a result from the records in reverse order.
        var reversed = TrialResult.FromRecords(a.Records.Reverse(), a.Settings);
        Assert.Equal(a.Records.Select(r => r.Seed), reversed.Records.Select(r => r.Seed));
        Assert.Equal(a.MedianScore, reversed.MedianScore);
        Assert.Equal(a.Evaluations.P90, reversed.Evaluations.P90);

        Assert.Equal(a.Records.Select(r => r.Seed), b.Records.Select(r => r.Seed));
        Assert.Equal(a.SuccessRate, b.SuccessRate);
        Assert.Equal(a.MedianScore, b.MedianScore);
        Assert.Equal(a.P10Score, b.P10Score);
        Assert.Equal(a.P90Score, b.P90Score);
        Assert.Equal(a.Evaluations.P90, b.Evaluations.P90);
        Assert.Equal(a.P90IterationsToConverge, b.P90IterationsToConverge);
    }

    [Fact]
    public void A_hundred_run_trial_exposes_every_metric()
    {
        var result = Trial.Of(Fake.Scores(s => s, s => (long)s * 3)).Runs(100).TargetScore(51).Run();

        Assert.Equal(100, result.Records.Count);
        Assert.Equal(0.51, result.SuccessRate);
        Assert.Equal(1, result.BestScore);
        Assert.Equal(50.5, result.MedianScore);
        Assert.Equal(10.9, result.P10Score, 9);
        Assert.Equal(90.1, result.P90Score, 9);
        Assert.Equal(100, result.MedianIterationsToConverge);
        Assert.True(double.IsPositiveInfinity(result.P90IterationsToConverge)); // 49 runs never converged
        Assert.True(double.IsFinite(result.MedianTimeToConverge));
        Assert.True(double.IsPositiveInfinity(result.P90TimeToConverge));
        Assert.Equal(151.5, result.Evaluations.Median);
        Assert.All(result.Records, r => Assert.Equal(r.BestScore <= 51, r.Succeeded));
        Assert.All(result.Records, r => Assert.True(r.Duration >= TimeSpan.Zero));
    }

    [Fact]
    public void Maximising_trial_ranks_scores_upwards()
    {
        var result = Trial.Of(Fake.Scores(s => s, objective: Objective.Maximise)).Runs(10).Objective(Objective.Maximise).TargetScore(8).Run();
        Assert.Equal(10, result.BestScore);
        Assert.Equal(3, result.Successes);
    }

    [Fact]
    public void Objective_is_read_from_the_runs_when_not_declared()
    {
        // A maximising run that falls short of the target must fail, even though the trial never
        // calls Objective(...). Judging it as minimise would count every shortfall as a success.
        var result = Trial.Of(Fake.Scores(s => s, objective: Objective.Maximise)).Runs(10).TargetScore(8).Run();
        Assert.Equal(Objective.Maximise, result.Settings.Objective);
        Assert.Equal(3, result.Successes);
        Assert.Equal(10, result.BestScore);
    }

    [Fact]
    public void Real_maximising_run_is_judged_upwards_without_a_declared_objective()
    {
        var result = Trial
            .Of(ctx =>
            {
                var problem = new Distance();
                var state = 0;
                // Maximising |x - 50| from 0 with a tiny budget cannot reach 1,000.
                return HillClimbing.FirstImprovement(ref problem, ref state, new ClimbOptions { Seed = ctx.Seed, Objective = Objective.Maximise, Stop = ctx.Stop });
            })
            .Runs(10)
            .StopAfter(iterations: 20)
            .TargetScore(1_000)
            .Run();

        Assert.Equal(0, result.Successes);
    }

    [Fact]
    public void Declared_objective_that_disagrees_with_the_runs_throws()
    {
        var trial = Trial.Of(Fake.Scores(s => s)).Runs(10).Objective(Objective.Maximise).TargetScore(8);
        var error = Assert.Throws<InvalidOperationException>(() => trial.Run());
        Assert.Contains("Objective(Maximise)", error.Message);
    }

    [Fact]
    public void Target_comparison_uses_an_epsilon()
    {
        var result = Trial.Of(Fake.Scores(s => 1.0 + 1e-12)).Runs(5).TargetScore(1.0).Run();
        Assert.Equal(1.0, result.SuccessRate);
    }

    [Fact]
    public void Custom_success_criterion_is_applied()
    {
        var result = Trial.Of(Fake.Scores(s => s)).Runs(10).SuccessWhen(r => r.Seed % 2 == 0).Run();
        Assert.Equal(5, result.Successes);
    }
}
