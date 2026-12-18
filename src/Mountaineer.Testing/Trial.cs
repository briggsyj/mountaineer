// Copyright (C) 2026 Mountaineer contributors
// SPDX-License-Identifier: LGPL-3.0-only

using System;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace Mountaineer.Testing;

/// <summary>What a trial passes to each run.</summary>
/// <param name="Seed">The run's seed: put it in the algorithm's options (<c>Seed = context.Seed</c>).</param>
/// <param name="Stop">The trial's stop rule: put it in the options (<c>Stop = context.Stop</c>).</param>
/// <param name="RunIndex">The run's position in the seed list.</param>
public readonly record struct TrialContext(ulong Seed, Stop Stop, int RunIndex);

/// <summary>Entry point for building a trial.</summary>
/// <example>
/// <code>
/// var result = await Trial
///     .Of(ctx =>
///     {
///         var problem = new Rastrigin(8);
///         var state = default(RastriginState);
///         return SimulatedAnnealing.Run(ref problem, ref state, options with { Seed = ctx.Seed, Stop = ctx.Stop });
///     })
///     .Runs(100)
///     .StopAfter(iterations: 10_000)
///     .TargetScore(0.01)
///     .RunAsync();
///
/// result.Should().HaveSuccessRate(atLeast: 0.9).HaveMedianScore(atMost: 0.05);
/// </code>
/// </example>
public static class Trial
{
    /// <summary>Starts a trial of the given run. The function must build its own problem and state, and use the context's seed and stop rule.</summary>
    /// <param name="run">Runs one search and returns its result.</param>
    public static TrialBuilder Of(Func<TrialContext, SearchResult> run) => new(run);
}

/// <summary>Configures and runs a trial. Each method returns the same builder.</summary>
public sealed class TrialBuilder
{
    private readonly Func<TrialContext, SearchResult> _run;
    private int? _runs;
    private SeedSource _seeds = SeedSource.Sequential();
    private Stop _stop;
    private Objective? _objective;
    private bool _allowIdentical;
    private Func<RunRecord, bool>? _success;
    private double? _target;
    private double _epsilon = 1e-9;
    private int _parallelism = Environment.ProcessorCount;
    private string? _name;

    internal TrialBuilder(Func<TrialContext, SearchResult> run)
    {
        ArgumentNullException.ThrowIfNull(run);
        _run = run;
    }

    /// <summary>Sets the number of runs. Defaults to the fixed seed count, or 100.</summary>
    /// <param name="runs">Number of runs.</param>
    public TrialBuilder Runs(int runs)
    {
        if (runs <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(runs));
        }

        _runs = runs;
        return this;
    }

    /// <summary>Sets where seeds come from. Defaults to <see cref="SeedSource.Sequential"/> from 1.</summary>
    /// <param name="seeds">The seed source.</param>
    public TrialBuilder Seeds(SeedSource seeds)
    {
        _seeds = seeds ?? throw new ArgumentNullException(nameof(seeds));
        return this;
    }

    /// <summary>Sets the stop rule passed to every run.</summary>
    /// <param name="stop">The stop rule.</param>
    public TrialBuilder Stop(Stop stop)
    {
        _stop = stop;
        return this;
    }

    /// <summary>Sets the stop rule passed to every run from its parts.</summary>
    /// <param name="iterations">Iteration limit.</param>
    /// <param name="time">Time limit. Makes results machine-dependent; prefer iterations.</param>
    /// <param name="noImprovement">No-improvement limit.</param>
    public TrialBuilder StopAfter(long? iterations = null, TimeSpan? time = null, long? noImprovement = null)
    {
        _stop = Mountaineer.Stop.After(iterations, time, _stop.TargetScore, noImprovement, _stop.CancellationToken);
        return this;
    }

    /// <summary>
    /// Asserts the objective direction. Optional: by default the trial uses the direction each run reports in
    /// <see cref="SearchResult.Objective"/>. If set, the trial fails when a run reports a different direction,
    /// so a mismatch cannot silently turn shortfalls into successes.
    /// </summary>
    /// <param name="objective">The objective.</param>
    public TrialBuilder Objective(Objective objective)
    {
        _objective = objective;
        return this;
    }

    /// <summary>
    /// A run succeeds when its best score is at least as good as <paramref name="score"/> (within the epsilon).
    /// Also adds the score to the stop rule, so iterations to converge are the iterations to reach it.
    /// </summary>
    /// <param name="score">The target score.</param>
    public TrialBuilder TargetScore(double score)
    {
        _target = score;
        _stop = _stop with { TargetScore = score };
        return this;
    }

    /// <summary>Sets a custom success criterion. Replaces any target-score criterion (the stop rule keeps its target).</summary>
    /// <param name="success">Returns true for a successful run.</param>
    public TrialBuilder SuccessWhen(Func<RunRecord, bool> success)
    {
        _success = success ?? throw new ArgumentNullException(nameof(success));
        _target = null;
        return this;
    }

    /// <summary>Sets the relative tolerance used in score comparisons. Defaults to 1e-9.</summary>
    /// <param name="epsilon">Relative tolerance.</param>
    public TrialBuilder Epsilon(double epsilon)
    {
        if (!(epsilon >= 0))
        {
            throw new ArgumentOutOfRangeException(nameof(epsilon));
        }

        _epsilon = epsilon;
        return this;
    }

    /// <summary>Sets how many runs execute at once. Defaults to the processor count; 1 runs sequentially.</summary>
    /// <param name="maxDegree">Maximum concurrent runs.</param>
    public TrialBuilder Parallelism(int maxDegree)
    {
        if (maxDegree <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(maxDegree));
        }

        _parallelism = maxDegree;
        return this;
    }

    /// <summary>
    /// Allows every run to produce identical results. By default the trial fails in that case, because it
    /// usually means the run function ignored <see cref="TrialContext.Seed"/>. Call this for deterministic
    /// algorithms, such as steepest ascent from a fixed start.
    /// </summary>
    public TrialBuilder AllowIdenticalRuns()
    {
        _allowIdentical = true;
        return this;
    }

    /// <summary>Names the trial. <see cref="TrialAssertions.MatchBaseline(Action{BaselineBuilder}, string)"/> uses it as the baseline name.</summary>
    /// <param name="name">The name.</param>
    public TrialBuilder Named(string name)
    {
        _name = string.IsNullOrWhiteSpace(name) ? throw new ArgumentException("A name is required.", nameof(name)) : name;
        return this;
    }

    /// <summary>Runs the trial on the thread pool.</summary>
    /// <param name="cancellationToken">Cancels runs that have not started.</param>
    public Task<TrialResult> RunAsync(CancellationToken cancellationToken = default) =>
        Task.Run(() => Run(cancellationToken), cancellationToken);

    /// <summary>Runs the trial and blocks until every run has finished.</summary>
    /// <param name="cancellationToken">Cancels runs that have not started.</param>
    public TrialResult Run(CancellationToken cancellationToken = default)
    {
        var runs = _runs ?? _seeds.Count ?? 100;
        var seeds = _seeds.Generate(runs);
        var records = new RunRecord[runs];
        var objectives = new Objective[runs];

        Parallel.For(0, runs, new ParallelOptions { MaxDegreeOfParallelism = _parallelism, CancellationToken = cancellationToken }, i =>
        {
            var start = Stopwatch.GetTimestamp();
            var result = _run(new TrialContext(seeds[i], _stop, i));
            var duration = Stopwatch.GetElapsedTime(start);
            records[i] = new RunRecord(seeds[i], result.BestScore, result.Iterations, result.Evaluations, duration, false, result.StopReason);
            objectives[i] = result.Objective;
        });

        var objective = ResolveObjective(objectives);
        if (!_allowIdentical && runs > 1 && records.All(r => r.BestScore.Equals(records[0].BestScore) && r.Iterations == records[0].Iterations && r.Evaluations == records[0].Evaluations))
        {
            throw new InvalidOperationException(
                $"All {runs} runs produced identical results (score {records[0].BestScore}, {records[0].Iterations} iterations). " +
                "Did the run function pass ctx.Seed to the algorithm's options? For a deterministic algorithm, call AllowIdenticalRuns().");
        }

        var settings = new TrialSettings(runs, _seeds, _stop, objective, _success is not null || _target is not null, _epsilon);
        for (var i = 0; i < runs; i++)
        {
            records[i] = records[i] with { Succeeded = IsSuccess(records[i], objective) };
        }

        return TrialResult.FromRecords(records, settings, _name);
    }

    private Objective ResolveObjective(Objective[] reported)
    {
        var distinct = reported.Distinct().ToArray();
        if (distinct.Length > 1)
        {
            throw new InvalidOperationException("Runs in one trial reported different objectives (some minimise, some maximise).");
        }

        var fromRuns = distinct.Length == 1 ? distinct[0] : Mountaineer.Objective.Minimise;
        if (_objective is { } chosen && chosen != fromRuns)
        {
            throw new InvalidOperationException(
                $"The trial is set to {chosen} but the runs reported {fromRuns}. Set Objective = Objective.{chosen} in the algorithm's options, or remove .Objective(...) from the trial.");
        }

        return fromRuns;
    }

    private bool IsSuccess(RunRecord record, Objective objective)
    {
        if (_success is not null)
        {
            return _success(record);
        }

        if (_target is { } target)
        {
            return objective == Mountaineer.Objective.Maximise
                ? Compare.AtLeast(record.BestScore, target, _epsilon)
                : Compare.AtMost(record.BestScore, target, _epsilon);
        }

        return false;
    }
}

internal static class Compare
{
    public static double Slack(double reference, double epsilon) => epsilon * Math.Max(1.0, Math.Abs(reference));

    public static bool AtMost(double value, double limit, double epsilon) =>
        value <= limit + (double.IsInfinity(limit) ? 0 : Slack(limit, epsilon));

    public static bool AtLeast(double value, double limit, double epsilon) =>
        value >= limit - (double.IsInfinity(limit) ? 0 : Slack(limit, epsilon));

    public static string Seeds(System.Collections.Generic.IEnumerable<ulong> seeds, int max = 20)
    {
        var list = seeds.ToList();
        if (list.Count == 0)
        {
            return "none";
        }

        var shown = string.Join(", ", list.Take(max));
        return list.Count > max ? $"{shown} … and {list.Count - max} more" : shown;
    }
}
