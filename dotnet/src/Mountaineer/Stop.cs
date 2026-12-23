// Copyright (C) 2026 Mountaineer contributors
// SPDX-License-Identifier: LGPL-3.0-only

using System;
using System.Threading;

namespace Mountaineer;

/// <summary>
/// Stopping rules for a run. Any combination can be set; the first rule met stops the run and is
/// reported as its <see cref="StopReason"/>.
/// </summary>
/// <example>
/// <code>
/// var stop = Stop.After(iterations: 1_000_000).OrAtScore(0.0).OrAfter(TimeSpan.FromSeconds(5));
/// </code>
/// </example>
public readonly record struct Stop
{
    private readonly long? _maxIterations;
    private readonly TimeSpan? _timeLimit;
    private readonly long? _noImprovementLimit;

    /// <summary>Stops after this many iterations. <c>null</c> means no limit. Must not be negative.</summary>
    public long? MaxIterations
    {
        get => _maxIterations;
        init => _maxIterations = value < 0 ? throw new ArgumentOutOfRangeException(nameof(MaxIterations), value, "Must not be negative.") : value;
    }

    /// <summary>Stops once this much wall-clock time has passed. <c>null</c> means no limit.</summary>
    /// <remarks>The clock is read every 256 evaluations, including inside a neighbourhood scan, so a run overshoots by at most 255 evaluations.</remarks>
    public TimeSpan? TimeLimit
    {
        get => _timeLimit;
        init => _timeLimit = value < TimeSpan.Zero ? throw new ArgumentOutOfRangeException(nameof(TimeLimit), value, "Must not be negative.") : value;
    }

    /// <summary>Stops once a state at least as good as this score is found. <c>null</c> means no target.</summary>
    public double? TargetScore { get; init; }

    /// <summary>Stops when the best score has not improved for this many iterations. <c>null</c> means no limit. Must be positive.</summary>
    public long? NoImprovementLimit
    {
        get => _noImprovementLimit;
        init => _noImprovementLimit = value <= 0 ? throw new ArgumentOutOfRangeException(nameof(NoImprovementLimit), value, "Must be positive.") : value;
    }

    /// <summary>Stops when this token is cancelled.</summary>
    /// <remarks>Checked every 256 evaluations, including inside a neighbourhood scan.</remarks>
    public CancellationToken CancellationToken { get; init; }

    /// <summary>Gets whether any rule is set.</summary>
    public bool HasAnyRule =>
        MaxIterations.HasValue || TimeLimit.HasValue || TargetScore.HasValue || NoImprovementLimit.HasValue ||
        CancellationToken.CanBeCanceled;

    /// <summary>Creates stopping rules from any combination of limits.</summary>
    /// <param name="iterations">Iteration limit.</param>
    /// <param name="time">Time limit.</param>
    /// <param name="targetScore">Target score.</param>
    /// <param name="noImprovement">No-improvement limit, in iterations.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <exception cref="ArgumentOutOfRangeException">A limit is negative, or the no-improvement limit is not positive.</exception>
    public static Stop After(
        long? iterations = null,
        TimeSpan? time = null,
        double? targetScore = null,
        long? noImprovement = null,
        CancellationToken cancellationToken = default)
    {
        return new Stop
        {
            MaxIterations = iterations,
            TimeLimit = time,
            TargetScore = targetScore,
            NoImprovementLimit = noImprovement,
            CancellationToken = cancellationToken,
        };
    }

    /// <summary>Stops when a state at least as good as <paramref name="score"/> is found.</summary>
    /// <param name="score">The target score.</param>
    public static Stop AtScore(double score) => new() { TargetScore = score };

    /// <summary>Stops when <paramref name="token"/> is cancelled.</summary>
    /// <param name="token">The cancellation token.</param>
    public static Stop When(CancellationToken token) => new() { CancellationToken = token };

    /// <summary>Returns a copy that also stops after <paramref name="iterations"/> iterations.</summary>
    /// <param name="iterations">Iteration limit.</param>
    public Stop OrAfter(long iterations) => this with { MaxIterations = iterations };

    /// <summary>Returns a copy that also stops after <paramref name="time"/>.</summary>
    /// <param name="time">Time limit.</param>
    public Stop OrAfter(TimeSpan time) => this with { TimeLimit = time };

    /// <summary>Returns a copy that also stops at <paramref name="score"/>.</summary>
    /// <param name="score">Target score.</param>
    public Stop OrAtScore(double score) => this with { TargetScore = score };

    /// <summary>Returns a copy that also stops after <paramref name="iterations"/> iterations without improvement.</summary>
    /// <param name="iterations">No-improvement limit.</param>
    public Stop OrNoImprovementFor(long iterations) => this with { NoImprovementLimit = iterations };

    /// <summary>Returns a copy that also stops when <paramref name="token"/> is cancelled.</summary>
    /// <param name="token">Cancellation token.</param>
    public Stop OrWhen(CancellationToken token) => this with { CancellationToken = token };
}
