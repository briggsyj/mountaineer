// Copyright (C) 2026 Mountaineer contributors
// SPDX-License-Identifier: LGPL-3.0-only

using System;
using System.Linq;
using System.Threading;
using Xunit;

namespace Mountaineer.Testing.Tests;

/// <summary>Spec: framework-agnostic assertions, failure messages, confidence bounds, sample size, machine independence.</summary>
public class AssertionTests
{
    [Fact]
    public void Failing_assertion_throws()
    {
        var result = Fake.WithFailures(100, Enumerable.Range(1, 50).Select(i => (ulong)i).ToHashSet()).Run();
        Assert.Throws<TrialAssertionException>(() => result.Should().HaveSuccessRate(atLeast: 0.9));
    }

    [Fact]
    public void Passing_assertions_chain()
    {
        var result = Trial.Of(Fake.Scores(s => 0.0)).Runs(100).TargetScore(0).Run();
        result.Should()
            .HaveSuccessRate(atLeast: 0.95)
            .HaveMedianScore(atMost: 0.1)
            .HaveScorePercentile(90, atMost: 0.1, atLeast: -0.1)
            .ConvergeWithin(iterations: 100)
            .HaveEvaluations(atMost: 1_001);
    }

    [Fact]
    public void Success_rate_message_gives_expected_observed_bound_and_seeds()
    {
        var failing = new ulong[] { 7, 19, 33, 41, 52, 60, 71, 88, 95 }.ToHashSet();
        var result = Fake.WithFailures(100, failing).Run();

        var ex = Assert.Throws<TrialAssertionException>(() => result.Should().HaveSuccessRate(atLeast: 0.95));

        Assert.Contains("≥ 95.0%", ex.Message);
        Assert.Contains("91/100", ex.Message);
        Assert.Contains("lower bound 83.8%", ex.Message); // Wilson, z = 1.96
        Assert.Contains("95.0% Wilson interval", ex.Message);
        Assert.Contains("Failing seeds: 7, 19, 33, 41, 52, 60, 71, 88, 95", ex.Message);
    }

    [Fact]
    public void Rerunning_a_failing_seed_reproduces_it()
    {
        var cooling = new GeometricCooling(0.9);
        var options = new AnnealingOptions { InitialTemperature = 2.0, Stop = Stop.After(iterations: 30) };
        SearchResult RunSeed(ulong seed)
        {
            var problem = new Distance();
            var state = 0;
            return SimulatedAnnealing.Run(ref problem, ref state, cooling, options with { Seed = seed });
        }

        var result = Trial.Of(ctx => RunSeed(ctx.Seed)).Runs(100).TargetScore(0).Run();
        var failed = result.Records.First(r => !r.Succeeded);
        var replay = RunSeed(failed.Seed);

        Assert.Equal(failed.BestScore, replay.BestScore);
        Assert.Equal(failed.Iterations, replay.Iterations);
        Assert.Equal(failed.Evaluations, replay.Evaluations);
    }

    [Fact]
    public void Observed_rate_above_threshold_but_not_proven_fails()
    {
        var result = Fake.WithFailures(100, new ulong[] { 10, 20, 30 }.ToHashSet()).Run();
        Assert.Equal(0.97, result.SuccessRate);

        var ex = Assert.Throws<TrialAssertionException>(() => result.Should().HaveSuccessRate(atLeast: 0.95));
        Assert.Contains("97/100", ex.Message);
    }

    [Fact]
    public void Confidence_level_is_configurable()
    {
        var result = Fake.WithFailures(100, new ulong[] { 10, 20, 30 }.ToHashSet()).Run();
        result.Should().HaveSuccessRate(atLeast: 0.92, confidence: 0.80); // Wilson lower bound ≈ 0.946 at 80%
        Assert.Throws<TrialAssertionException>(() => result.Should().HaveSuccessRate(atLeast: 0.92, confidence: 0.99));
    }

    [Fact]
    public void Too_few_runs_fail_before_asserting_with_the_runs_needed()
    {
        // All 20 runs succeed, so the failure can only come from the sample-size check.
        var result = Trial.Of(Fake.Scores(s => 0.0)).Runs(20).TargetScore(0).Run();
        var ex = Assert.Throws<TrialAssertionException>(() => result.Should().HaveSuccessRate(atLeast: 0.95));

        Assert.StartsWith("Too few runs", ex.Message);
        Assert.Contains("at least 73 runs with zero failures", ex.Message);
        Assert.Equal(73, Statistics.RunsNeededToProve(0.95));
    }

    [Fact]
    public void Proving_a_hundred_percent_is_reported_as_impossible()
    {
        var result = Trial.Of(Fake.Scores(s => 0.0)).Runs(100).TargetScore(0).Run();
        var ex = Assert.Throws<TrialAssertionException>(() => result.Should().HaveSuccessRate(atLeast: 1.0));
        Assert.Contains("No number of runs", ex.Message);
    }

    [Fact]
    public void Median_is_asserted_on_the_bootstrap_bound_not_the_observed_value()
    {
        // Scores 1..100: observed median 50.5, but the 95% interval reaches above 55.
        var result = Trial.Of(Fake.Scores(s => s)).Runs(100).Run();
        Assert.Equal(50.5, result.MedianScore);

        var ex = Assert.Throws<TrialAssertionException>(() => result.Should().HaveMedianScore(atMost: 55));
        Assert.Contains("upper bound of 95.0% bootstrap interval", ex.Message);
        Assert.Contains("observed 50.5", ex.Message);
        Assert.Contains("Seeds above 55: 56, 57", ex.Message);

        result.Should().HaveMedianScore(atMost: 70, atLeast: 30);
    }

    [Fact]
    public void Bootstrap_intervals_are_repeatable()
    {
        var values = Enumerable.Range(1, 50).Select(i => (double)i).ToArray();
        var a = Statistics.BootstrapInterval(values, s => s.Average());
        var b = Statistics.BootstrapInterval(values, s => s.Average());
        Assert.Equal(a, b);
        Assert.True(a.Lower < 25.5 && a.Upper > 25.5);
    }

    [Fact]
    public void Convergence_counts_failed_runs_as_never_converging()
    {
        var result = Fake.WithFailures(100, Enumerable.Range(1, 20).Select(i => (ulong)i).ToHashSet()).Run();
        var ex = Assert.Throws<TrialAssertionException>(() => result.Should().ConvergeWithin(iterations: 1_000, percentile: 90));
        Assert.Contains("∞", ex.Message);
        result.Should().ConvergeWithin(iterations: 1_000, percentile: 50);
    }

    [Fact]
    public void Wilson_and_normal_quantile_match_known_values()
    {
        Assert.Equal(1.959964, Statistics.CriticalValue(0.95), 5);
        Assert.Equal(2.575829, Statistics.CriticalValue(0.99), 5);
        var (lower, upper) = Statistics.WilsonInterval(91, 100);
        Assert.Equal(0.8377, lower, 4);
        Assert.Equal(0.9519, upper, 4);
    }

    [Fact]
    public void Default_assertions_ignore_elapsed_time()
    {
        SearchResult Run(TrialContext ctx, int sleepMs)
        {
            Thread.Sleep(sleepMs);
            return new SearchResult(ctx.Seed % 10 == 0 ? 1 : 0, 50, 500, TimeSpan.Zero, StopReason.MaxIterations, 0);
        }

        var fast = Trial.Of(ctx => Run(ctx, 0)).Runs(100).TargetScore(0).Run();
        var slow = Trial.Of(ctx => Run(ctx, 20)).Runs(100).TargetScore(0).Parallelism(4).Run();
        Assert.True(slow.Durations.Median > fast.Durations.Median);

        foreach (var result in new[] { fast, slow })
        {
            result.Should()
                .HaveSuccessRate(atLeast: 0.8)
                .HaveMedianScore(atMost: 0)
                .ConvergeWithin(iterations: 50, percentile: 50)
                .HaveEvaluations(atMost: 500);
        }

        // Time is reported, and only an explicit time assertion uses it.
        Assert.Throws<TrialAssertionException>(() => slow.Should().ConvergeWithinTime(TimeSpan.FromMilliseconds(0.5), percentile: 50));
    }
}
