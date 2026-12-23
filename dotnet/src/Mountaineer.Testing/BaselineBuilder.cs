// Copyright (C) 2026 Mountaineer contributors
// SPDX-License-Identifier: LGPL-3.0-only

using System;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;

namespace Mountaineer.Testing;

/// <summary>Which way a tracked metric counts as better.</summary>
public enum MetricDirection
{
    /// <summary>Larger values are better (for example success rate).</summary>
    HigherIsBetter,

    /// <summary>Smaller values are better (for example evaluations).</summary>
    LowerIsBetter,
}

/// <summary>How far a metric may move in the worse direction before it counts as regressed.</summary>
public readonly record struct Tolerance
{
    private Tolerance(double amount, bool relative)
    {
        if (!(amount >= 0) || double.IsInfinity(amount))
        {
            throw new ArgumentOutOfRangeException(nameof(amount), "A tolerance must be a non-negative, finite number.");
        }

        Amount = amount;
        IsRelative = relative;
    }

    /// <summary>The tolerance amount.</summary>
    public double Amount { get; }

    /// <summary>Whether <see cref="Amount"/> is a fraction of the baseline value rather than an absolute amount.</summary>
    public bool IsRelative { get; }

    /// <summary>An absolute tolerance, such as 0.03 on a success rate.</summary>
    /// <param name="amount">The absolute amount.</param>
    public static Tolerance Absolute(double amount) => new(amount, false);

    /// <summary>A tolerance relative to the baseline value, such as 0.02 for 2%.</summary>
    /// <param name="fraction">The fraction of the baseline value.</param>
    public static Tolerance Relative(double fraction) => new(fraction, true);

    /// <summary>The tolerance in metric units for a given baseline value.</summary>
    /// <param name="baseline">The baseline value.</param>
    public double For(double baseline) => IsRelative ? Amount * Math.Abs(baseline) : Amount;

    /// <inheritdoc />
    public override string ToString() => IsRelative ? $"±{Amount:P1}" : $"±{Amount}";
}

/// <summary>A metric tracked by a baseline.</summary>
/// <param name="Name">Name in the baseline file, such as <c>medianScore</c>.</param>
/// <param name="Select">Reads the metric from a trial result.</param>
/// <param name="Tolerance">Allowed movement in the worse direction.</param>
/// <param name="Direction">Which way is better.</param>
/// <param name="TimeBased">Whether the metric depends on wall-clock time (skipped when the environment differs).</param>
public sealed record TrackedMetric(string Name, Func<TrialResult, double> Select, Tolerance Tolerance, MetricDirection Direction, bool TimeBased);

/// <summary>Configures a baseline check: tracked metrics, tolerances, folder and confidence.</summary>
public sealed class BaselineBuilder
{
    private readonly List<(string Name, Func<TrialResult, double> Select, Tolerance Tolerance, MetricDirection? Direction, bool? TimeBased)> _metrics = new();

    internal BaselineBuilder(string name)
    {
        if (string.IsNullOrWhiteSpace(name) || name.IndexOfAny(System.IO.Path.GetInvalidFileNameChars()) >= 0)
        {
            throw new ArgumentException("A baseline name must be a valid file name.", nameof(name));
        }

        Name = name;
    }

    /// <summary>The baseline name.</summary>
    public string Name { get; }

    internal string CallerFilePath { get; init; } = "";

    /// <summary>The folder for this baseline, if overridden.</summary>
    public string? Folder { get; private set; }

    /// <summary>Confidence level for metric intervals. Defaults to 0.95.</summary>
    public double ConfidenceLevel { get; private set; } = 0.95;

    /// <summary>
    /// Tracks a metric. Its name comes from the property path (<c>m =&gt; m.Evaluations.P90</c> becomes <c>evaluationsP90</c>)
    /// unless <paramref name="name"/> is given. For the built-in <see cref="TrialResult"/> metrics the direction is
    /// inferred (success rate: higher is better; scores: the trial's objective; iterations, evaluations and
    /// times: lower is better). For any other metric, <paramref name="direction"/> is required.
    /// </summary>
    /// <param name="metric">Reads the metric.</param>
    /// <param name="tolerance">Allowed movement in the worse direction.</param>
    /// <param name="direction">Which way is better.</param>
    /// <param name="name">Name in the baseline file.</param>
    /// <param name="timeBased">Whether the metric depends on wall-clock time. Inferred for the built-in duration and time-to-converge metrics; false otherwise.</param>
    public BaselineBuilder Track(Expression<Func<TrialResult, double>> metric, Tolerance tolerance, MetricDirection? direction = null, string? name = null, bool? timeBased = null)
    {
        ArgumentNullException.ThrowIfNull(metric);
        name ??= NameOf(metric.Body) ?? throw new ArgumentException("Could not derive a name from the expression; pass name: explicitly.", nameof(metric));
        if (_metrics.Any(m => m.Name == name))
        {
            throw new ArgumentException($"Metric '{name}' is tracked twice.", nameof(metric));
        }

        if (direction is null && Infer(name) is null)
        {
            throw new ArgumentException(
                $"Cannot infer which way '{name}' is better, because it is not a built-in TrialResult metric. Pass direction: explicitly.",
                nameof(direction));
        }

        _metrics.Add((name, metric.Compile(), tolerance, direction, timeBased));
        return this;
    }

    /// <summary>Stores this baseline in <paramref name="folder"/> instead of the default.</summary>
    /// <param name="folder">An absolute folder, or one relative to the current directory.</param>
    public BaselineBuilder InFolder(string folder)
    {
        Folder = folder;
        return this;
    }

    /// <summary>Sets the confidence level for metric intervals.</summary>
    /// <param name="confidence">Two-sided confidence level.</param>
    public BaselineBuilder Confidence(double confidence)
    {
        Statistics.RequireConfidence(confidence);
        ConfidenceLevel = confidence;
        return this;
    }

    internal IReadOnlyList<TrackedMetric> Resolve(TrialResult result)
    {
        if (_metrics.Count == 0)
        {
            if (result.Settings.HasSuccessCriterion)
            {
                Track(m => m.SuccessRate, Tolerance.Absolute(0.05));
            }

            Track(m => m.MedianScore, Tolerance.Relative(0.05));
            Track(m => m.Evaluations.Median, Tolerance.Relative(0.10));
        }

        return _metrics.Select(m =>
        {
            var inferred = Infer(m.Name);
            var direction = m.Direction ?? inferred!.Value.Kind switch
            {
                MetricKind.Higher => MetricDirection.HigherIsBetter,
                MetricKind.Score => result.Settings.Objective == Objective.Maximise ? MetricDirection.HigherIsBetter : MetricDirection.LowerIsBetter,
                _ => MetricDirection.LowerIsBetter,
            };
            var timeBased = m.TimeBased ?? (inferred?.TimeBased ?? false);
            return new TrackedMetric(m.Name, m.Select, m.Tolerance, direction, timeBased);
        }).ToArray();
    }

    private enum MetricKind
    {
        Higher,
        Lower,
        Score,
    }

    // Direction is inferred only for names derived from TrialResult's own properties, whose meaning is
    // known. Guessing from substrings would let a custom metric such as "wins" silently become
    // lower-is-better, turning real improvements into regressions.
    private static (MetricKind Kind, bool TimeBased)? Infer(string name)
    {
        static bool Under(string name, string root) => name == root || (name.StartsWith(root, StringComparison.Ordinal) && name.Length > root.Length && char.IsUpper(name[root.Length]));

        if (name is "successRate" or "successes")
        {
            return (MetricKind.Higher, false);
        }

        if (name is "bestScore" or "medianScore" or "p10Score" or "p90Score" || Under(name, "scores"))
        {
            return (MetricKind.Score, false);
        }

        if (name is "medianTimeToConverge" or "p90TimeToConverge" || Under(name, "durations") || Under(name, "timeToConverge"))
        {
            return (MetricKind.Lower, true);
        }

        if (name is "medianIterationsToConverge" or "p90IterationsToConverge" || Under(name, "iterations") || Under(name, "evaluations") || Under(name, "iterationsToConverge"))
        {
            return (MetricKind.Lower, false);
        }

        return null;
    }

    private static string? NameOf(Expression body)
    {
        var parts = new List<string>();
        var current = body;
        while (current is MemberExpression member)
        {
            parts.Insert(0, member.Member.Name);
            current = member.Expression;
        }

        if (current is not ParameterExpression || parts.Count == 0)
        {
            return null;
        }

        var joined = string.Concat(parts);
        return char.ToLowerInvariant(joined[0]) + joined[1..];
    }
}
