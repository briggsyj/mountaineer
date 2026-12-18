// Copyright (C) 2026 Mountaineer contributors
// SPDX-License-Identifier: LGPL-3.0-only

using System;
using System.Collections.Generic;
using System.Linq;

namespace Mountaineer.Testing;

/// <summary>One run of a trial.</summary>
/// <param name="Seed">The run's seed. Running the trial's factory with this seed reproduces the run exactly.</param>
/// <param name="BestScore">The best score found.</param>
/// <param name="Iterations">Iterations run.</param>
/// <param name="Evaluations">Objective evaluations.</param>
/// <param name="Duration">Wall-clock duration. Reported, not asserted by default.</param>
/// <param name="Succeeded">Whether the run met the trial's success criterion.</param>
/// <param name="StopReason">Why the run stopped.</param>
public sealed record RunRecord(
    ulong Seed,
    double BestScore,
    long Iterations,
    long Evaluations,
    TimeSpan Duration,
    bool Succeeded,
    StopReason StopReason);

/// <summary>Order statistics of one per-run quantity.</summary>
public sealed class MetricSummary
{
    private readonly double[] _sorted;

    internal MetricSummary(IEnumerable<double> values)
    {
        _sorted = values.ToArray();
        Array.Sort(_sorted);
    }

    /// <summary>The values, in ascending order.</summary>
    public IReadOnlyList<double> Values => _sorted;

    /// <summary>The smallest value.</summary>
    public double Min => _sorted.Length == 0 ? double.NaN : _sorted[0];

    /// <summary>The largest value.</summary>
    public double Max => _sorted.Length == 0 ? double.NaN : _sorted[^1];

    /// <summary>The mean.</summary>
    public double Mean => _sorted.Length == 0 ? double.NaN : _sorted.Average();

    /// <summary>The median (50th percentile).</summary>
    public double Median => Percentile(50);

    /// <summary>The 10th percentile.</summary>
    public double P10 => Percentile(10);

    /// <summary>The 90th percentile.</summary>
    public double P90 => Percentile(90);

    /// <summary>Any percentile, from 0 to 100, by linear interpolation.</summary>
    /// <param name="percentile">Percentile from 0 to 100.</param>
    public double Percentile(double percentile) => Statistics.Percentile(_sorted, percentile);
}

/// <summary>The settings a trial ran with. They make up the baseline config hash.</summary>
/// <param name="Runs">Number of runs.</param>
/// <param name="Seeds">The seed source.</param>
/// <param name="Stop">The stop rule passed to every run.</param>
/// <param name="Objective">Whether lower or higher scores are better.</param>
/// <param name="HasSuccessCriterion">Whether a success criterion was set.</param>
/// <param name="Epsilon">Relative tolerance for score comparisons.</param>
public sealed record TrialSettings(int Runs, SeedSource Seeds, Stop Stop, Objective Objective, bool HasSuccessCriterion, double Epsilon);

/// <summary>The outcome of a trial: every run record, sorted by seed, and summary metrics.</summary>
public sealed class TrialResult
{
    private TrialResult(IReadOnlyList<RunRecord> records, TrialSettings settings, string? name)
    {
        Records = records;
        Settings = settings;
        Name = name;
        Successes = records.Count(r => r.Succeeded);

        Scores = new MetricSummary(records.Select(r => r.BestScore));
        Iterations = new MetricSummary(records.Select(r => (double)r.Iterations));
        Evaluations = new MetricSummary(records.Select(r => (double)r.Evaluations));
        Durations = new MetricSummary(records.Select(r => r.Duration.TotalMilliseconds));

        // A run that never succeeded has not converged: it counts as infinitely slow, so a percentile
        // that reaches into failed runs is infinite rather than flatteringly small.
        var converged = settings.HasSuccessCriterion;
        IterationsToConverge = new MetricSummary(records.Select(r => !converged || r.Succeeded ? r.Iterations : double.PositiveInfinity));
        TimeToConverge = new MetricSummary(records.Select(r => !converged || r.Succeeded ? r.Duration.TotalMilliseconds : double.PositiveInfinity));
    }

    /// <summary>The trial's name, if it was given one. Used as the default baseline name.</summary>
    public string? Name { get; }

    /// <summary>The settings the trial ran with.</summary>
    public TrialSettings Settings { get; }

    /// <summary>Every run, sorted by seed.</summary>
    public IReadOnlyList<RunRecord> Records { get; }

    /// <summary>Number of runs.</summary>
    public int Runs => Records.Count;

    /// <summary>Number of successful runs.</summary>
    public int Successes { get; }

    /// <summary>Share of runs that succeeded.</summary>
    public double SuccessRate => Runs == 0 ? double.NaN : (double)Successes / Runs;

    /// <summary>The best score across all runs, in the trial's objective direction.</summary>
    public double BestScore => Settings.Objective == Objective.Maximise ? Scores.Max : Scores.Min;

    /// <summary>The median best score.</summary>
    public double MedianScore => Scores.Median;

    /// <summary>The 10th percentile of best scores (ascending order, whatever the objective).</summary>
    public double P10Score => Scores.P10;

    /// <summary>The 90th percentile of best scores (ascending order, whatever the objective).</summary>
    public double P90Score => Scores.P90;

    /// <summary>Best scores of all runs.</summary>
    public MetricSummary Scores { get; }

    /// <summary>Iterations of all runs.</summary>
    public MetricSummary Iterations { get; }

    /// <summary>Evaluations of all runs: the default, machine-independent cost metric.</summary>
    public MetricSummary Evaluations { get; }

    /// <summary>Wall-clock duration of all runs, in milliseconds.</summary>
    public MetricSummary Durations { get; }

    /// <summary>Iterations each run took to succeed; infinite for runs that did not. All runs' iterations if there is no success criterion.</summary>
    public MetricSummary IterationsToConverge { get; }

    /// <summary>Milliseconds each run took to succeed; infinite for runs that did not. Machine-dependent, so not asserted by default.</summary>
    public MetricSummary TimeToConverge { get; }

    /// <summary>Median of <see cref="IterationsToConverge"/>.</summary>
    public double MedianIterationsToConverge => IterationsToConverge.Median;

    /// <summary>90th percentile of <see cref="IterationsToConverge"/>.</summary>
    public double P90IterationsToConverge => IterationsToConverge.P90;

    /// <summary>Median of <see cref="TimeToConverge"/>, in milliseconds.</summary>
    public double MedianTimeToConverge => TimeToConverge.Median;

    /// <summary>90th percentile of <see cref="TimeToConverge"/>, in milliseconds.</summary>
    public double P90TimeToConverge => TimeToConverge.P90;

    /// <summary>Starts a fluent chain of assertions that throw <see cref="TrialAssertionException"/> on failure.</summary>
    public TrialAssertions Should() => new(this);

    /// <summary>Builds a result from run records (sorted by seed here), for example from a resample.</summary>
    /// <param name="records">The run records.</param>
    /// <param name="settings">The trial settings.</param>
    /// <param name="name">The trial name.</param>
    public static TrialResult FromRecords(IEnumerable<RunRecord> records, TrialSettings settings, string? name = null) =>
        new(records.OrderBy(r => r.Seed).ToArray(), settings, name);

    internal TrialResult Resampled(IReadOnlyList<RunRecord> records) => new(records, Settings, Name);
}
