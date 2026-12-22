// Copyright (C) 2026 Mountaineer contributors
// SPDX-License-Identifier: LGPL-3.0-only

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Runtime.CompilerServices;

namespace Mountaineer.Testing;

/// <summary>Thrown when a trial assertion or baseline check fails. Works in any test framework.</summary>
public class TrialAssertionException : Exception
{
    /// <summary>Creates the exception.</summary>
    /// <param name="message">What was expected, what was observed, the bound used and the failing seeds.</param>
    public TrialAssertionException(string message)
        : base(message)
    {
    }
}

/// <summary>
/// Fluent quality assertions on a <see cref="TrialResult"/>. Each check asserts on a confidence bound,
/// not the raw observed value, so a small or unlucky sample cannot pass by chance.
/// </summary>
public sealed class TrialAssertions
{
    private readonly List<BaselineReport> _reports = new();

    internal TrialAssertions(TrialResult result) => Result = result;

    /// <summary>The trial being checked.</summary>
    public TrialResult Result { get; }

    /// <summary>Reports from every <c>MatchBaseline</c> call on this chain, including notes about improvements.</summary>
    public IReadOnlyList<BaselineReport> BaselineReports => _reports;

    /// <summary>
    /// Asserts that the success rate is at least <paramref name="atLeast"/>, proven by the lower bound of the
    /// Wilson score interval. Fails fast if the trial has too few runs to prove it even with no failures.
    /// </summary>
    /// <remarks>
    /// The bound is the lower end of a <em>two-sided</em> interval at <paramref name="confidence"/>, as the spec
    /// requires, so at the default 0.95 it is effectively a 97.5% one-sided bound: conservative, at the cost of
    /// needing more runs (73 rather than 59 to prove 95% with no failures).
    /// </remarks>
    /// <param name="atLeast">Required success rate, from 0 to 1.</param>
    /// <param name="confidence">Two-sided confidence level. Defaults to 0.95.</param>
    public TrialAssertions HaveSuccessRate(double atLeast, double confidence = 0.95)
    {
        Statistics.RequireConfidence(confidence);
        if (!Result.Settings.HasSuccessCriterion)
        {
            throw new InvalidOperationException("The trial has no success criterion. Call TargetScore(...) or SuccessWhen(...) on the trial.");
        }

        var needed = Statistics.RunsNeededToProve(atLeast, confidence);
        if (needed is null || Result.Runs < needed)
        {
            var advice = needed is null
                ? "No number of runs can prove a 100% success rate; assert a lower rate."
                : $"It needs at least {needed} runs with zero failures; the trial has {Result.Runs}. Increase Runs(...) or lower the threshold.";
            Fail($"Too few runs: proving success rate ≥ {Pct(atLeast)} at {Pct(confidence)} confidence (Wilson lower bound) is impossible with {Result.Runs} runs. {advice}");
        }

        var (lower, upper) = Statistics.WilsonInterval(Result.Successes, Result.Runs, confidence);
        if (!(lower >= atLeast))
        {
            var failing = Result.Records.Where(r => !r.Succeeded).Select(r => r.Seed);
            Fail($"Expected success rate ≥ {Pct(atLeast)} (lower bound of {Pct(confidence)} Wilson interval); " +
                 $"observed {Result.Successes}/{Result.Runs} runs (lower bound {Pct(lower)}, upper {Pct(upper)}). " +
                 $"Failing seeds: {Compare.Seeds(failing)}.");
        }

        return this;
    }

    /// <summary>Asserts on the median best score, using a seeded bootstrap confidence interval.</summary>
    /// <param name="atMost">The whole interval must be at or below this.</param>
    /// <param name="atLeast">The whole interval must be at or above this.</param>
    /// <param name="confidence">Two-sided confidence level. Defaults to 0.95.</param>
    public TrialAssertions HaveMedianScore(double? atMost = null, double? atLeast = null, double confidence = 0.95) =>
        HaveScorePercentile(50, atMost, atLeast, confidence);

    /// <summary>Asserts on a percentile of best scores, using a seeded bootstrap confidence interval.</summary>
    /// <param name="percentile">Percentile from 0 to 100.</param>
    /// <param name="atMost">The whole interval must be at or below this.</param>
    /// <param name="atLeast">The whole interval must be at or above this.</param>
    /// <param name="confidence">Two-sided confidence level. Defaults to 0.95.</param>
    public TrialAssertions HaveScorePercentile(double percentile, double? atMost = null, double? atLeast = null, double confidence = 0.95) =>
        AssertStatistic(
            $"{Ordinal(percentile)} score",
            r => r.BestScore,
            percentile,
            atMost,
            atLeast,
            confidence);

    /// <summary>
    /// Asserts that runs converge (succeed) within <paramref name="iterations"/>, at the given percentile.
    /// Runs that never succeed count as never converging.
    /// </summary>
    /// <param name="iterations">Iteration budget.</param>
    /// <param name="percentile">Percentile from 0 to 100. Defaults to 90.</param>
    /// <param name="confidence">Two-sided confidence level. Defaults to 0.95.</param>
    public TrialAssertions ConvergeWithin(long iterations, double percentile = 90, double confidence = 0.95) =>
        AssertStatistic(
            $"{Ordinal(percentile)} iterations to converge",
            r => !Result.Settings.HasSuccessCriterion || r.Succeeded ? r.Iterations : double.PositiveInfinity,
            percentile,
            iterations,
            null,
            confidence);

    /// <summary>Asserts on a percentile of evaluations per run: the default machine-independent cost metric.</summary>
    /// <param name="atMost">Evaluation budget.</param>
    /// <param name="percentile">Percentile from 0 to 100. Defaults to 50.</param>
    /// <param name="confidence">Two-sided confidence level. Defaults to 0.95.</param>
    public TrialAssertions HaveEvaluations(double atMost, double percentile = 50, double confidence = 0.95) =>
        AssertStatistic($"{Ordinal(percentile)} evaluations", r => r.Evaluations, percentile, atMost, null, confidence);

    /// <summary>
    /// Asserts on wall-clock time to converge. Opt-in only: time depends on the machine, so no default
    /// check uses it. Prefer <see cref="ConvergeWithin"/>.
    /// </summary>
    /// <param name="time">Time budget.</param>
    /// <param name="percentile">Percentile from 0 to 100. Defaults to 90.</param>
    /// <param name="confidence">Two-sided confidence level. Defaults to 0.95.</param>
    public TrialAssertions ConvergeWithinTime(TimeSpan time, double percentile = 90, double confidence = 0.95) =>
        AssertStatistic(
            $"{Ordinal(percentile)} time to converge (ms)",
            r => !Result.Settings.HasSuccessCriterion || r.Succeeded ? r.Duration.TotalMilliseconds : double.PositiveInfinity,
            percentile,
            time.TotalMilliseconds,
            null,
            confidence);

    /// <summary>Compares the trial with the committed baseline named after the trial (see <see cref="TrialBuilder.Named"/>).</summary>
    /// <param name="configure">Chooses tracked metrics and tolerances. Defaults track success rate, median score and median evaluations.</param>
    /// <param name="callerFilePath">Filled in by the compiler; locates the default baselines folder next to the calling test file.</param>
    public TrialAssertions MatchBaseline(Action<BaselineBuilder>? configure = null, [CallerFilePath] string callerFilePath = "") =>
        MatchBaseline(Result.Name ?? throw new InvalidOperationException("The trial has no name. Pass a baseline name, or call Named(...) on the trial."), configure, callerFilePath);

    /// <summary>
    /// Compares the trial with the committed baseline <c>baselines/&lt;name&gt;.baseline.json</c>. Fails if a tracked
    /// metric regressed, if the baseline is missing (it is then recorded) or if the trial settings changed.
    /// </summary>
    /// <param name="name">The baseline name.</param>
    /// <param name="configure">Chooses tracked metrics and tolerances. Defaults track success rate, median score and median evaluations.</param>
    /// <param name="callerFilePath">Filled in by the compiler; locates the default baselines folder next to the calling test file.</param>
    public TrialAssertions MatchBaseline(string name, Action<BaselineBuilder>? configure = null, [CallerFilePath] string callerFilePath = "")
    {
        var builder = new BaselineBuilder(name) { CallerFilePath = callerFilePath };
        configure?.Invoke(builder);
        var report = Baselines.Check(Result, builder);
        _reports.Add(report);
        if (report.Failed)
        {
            Fail(report.Message);
        }

        return this;
    }

    private TrialAssertions AssertStatistic(string label, Func<RunRecord, double> value, double percentile, double? atMost, double? atLeast, double confidence)
    {
        Statistics.RequireConfidence(confidence);
        if (atMost is null && atLeast is null)
        {
            throw new ArgumentException("Give atMost, atLeast or both.");
        }

        var values = Result.Records.Select(value).OrderBy(v => v).ToArray();
        var observed = Statistics.Percentile(values, percentile);
        var (lower, upper) = Statistics.BootstrapInterval(
            Result.Records,
            sample => Statistics.Percentile(sample.Select(value).OrderBy(v => v).ToArray(), percentile),
            confidence);
        var eps = Result.Settings.Epsilon;

        if (atMost is { } max && !Compare.AtMost(upper, max, eps))
        {
            var failing = Result.Records.Where(r => !Compare.AtMost(value(r), max, eps)).Select(r => r.Seed);
            Fail($"Expected {label} ≤ {Num(max)} (upper bound of {Pct(confidence)} bootstrap interval); " +
                 $"observed {Num(observed)} ({Pct(confidence)} interval {Num(lower)} to {Num(upper)}, {Result.Runs} runs). " +
                 $"Seeds above {Num(max)}: {Compare.Seeds(failing)}.");
        }

        if (atLeast is { } min && !Compare.AtLeast(lower, min, eps))
        {
            var failing = Result.Records.Where(r => !Compare.AtLeast(value(r), min, eps)).Select(r => r.Seed);
            Fail($"Expected {label} ≥ {Num(min)} (lower bound of {Pct(confidence)} bootstrap interval); " +
                 $"observed {Num(observed)} ({Pct(confidence)} interval {Num(lower)} to {Num(upper)}, {Result.Runs} runs). " +
                 $"Seeds below {Num(min)}: {Compare.Seeds(failing)}.");
        }

        return this;
    }

    private void Fail(string message)
    {
        if (Result.Settings.Seeds.IsRandom)
        {
            message += $" Random seeds used (replay with SeedSource.Fixed): {string.Join(", ", Result.Records.Select(r => r.Seed))}.";
        }

        throw new TrialAssertionException(message);
    }

    internal static string Pct(double value) => (value * 100).ToString("0.0", CultureInfo.InvariantCulture) + "%";

    internal static string Num(double value) =>
        double.IsPositiveInfinity(value) ? "∞ (some runs never converged)" : value.ToString("0.####", CultureInfo.InvariantCulture);

    private static string Ordinal(double percentile) => percentile == 50 ? "median" : $"p{percentile.ToString(CultureInfo.InvariantCulture)}";
}
