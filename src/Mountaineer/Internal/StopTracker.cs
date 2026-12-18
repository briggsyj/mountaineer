// Copyright (C) 2026 Mountaineer contributors
// SPDX-License-Identifier: LGPL-3.0-only

using System;
using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Threading;

namespace Mountaineer.Internal;

/// <summary>
/// Evaluates stopping rules on the hot path. Scores are held as "keys" where lower is always better
/// (key = score for minimise, −score for maximise).
/// </summary>
internal readonly struct StopTracker
{
    private const long ClockMask = 255;

    private readonly long _maxIterations;
    private readonly long _deadline;
    private readonly double _targetKey;
    private readonly long _noImprovement;
    private readonly CancellationToken _token;
    private readonly bool _checkClock;
    private readonly long _timeLimitTicks;

    public StopTracker(in Stop stop, double sign, long startTimestamp)
    {
        _maxIterations = stop.MaxIterations ?? long.MaxValue;
        _timeLimitTicks = stop.TimeLimit is { } limit
            ? (long)Math.Min(limit.TotalSeconds * Stopwatch.Frequency, long.MaxValue / 4.0)
            : -1;
        _deadline = _timeLimitTicks >= 0 ? startTimestamp + _timeLimitTicks : long.MaxValue;
        _targetKey = stop.TargetScore is { } target ? sign * target : double.NegativeInfinity;
        _noImprovement = stop.NoImprovementLimit ?? long.MaxValue;
        _token = stop.CancellationToken;
        _checkClock = stop.TimeLimit.HasValue || _token.CanBeCanceled;
    }

    private StopTracker(in StopTracker other, long startTimestamp)
    {
        this = other;
        _deadline = _timeLimitTicks >= 0 ? startTimestamp + _timeLimitTicks : long.MaxValue;
    }

    /// <summary>Returns a copy whose time limit counts from <paramref name="startTimestamp"/>.</summary>
    public StopTracker Restarted(long startTimestamp) => new(this, startTimestamp);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public bool TargetReached(double key) => key <= _targetKey;

    /// <summary>Checks every rule except the target score, which is checked when the best improves.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public bool ShouldStop(long iterations, long sinceImprovement, out StopReason reason)
    {
        if (iterations >= _maxIterations)
        {
            reason = StopReason.MaxIterations;
            return true;
        }

        if (sinceImprovement >= _noImprovement)
        {
            reason = StopReason.NoImprovement;
            return true;
        }

        if (_checkClock && (iterations & ClockMask) == 0)
        {
            return CheckClock(out reason);
        }

        reason = StopReason.None;
        return false;
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private bool CheckClock(out StopReason reason)
    {
        if (_token.IsCancellationRequested)
        {
            reason = StopReason.Cancelled;
            return true;
        }

        if (Stopwatch.GetTimestamp() >= _deadline)
        {
            reason = StopReason.TimeLimit;
            return true;
        }

        reason = StopReason.None;
        return false;
    }
}

internal static class Run
{
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static double Sign(Objective objective) => objective == Objective.Maximise ? -1.0 : 1.0;

    public static TimeSpan Elapsed(long startTimestamp) =>
        TimeSpan.FromTicks((long)((Stopwatch.GetTimestamp() - startTimestamp) * ((double)TimeSpan.TicksPerSecond / Stopwatch.Frequency)));

    public static void RequireRule(in Stop stop, string paramName)
    {
        if (!stop.HasAnyRule)
        {
            throw new ArgumentException(
                "Configure at least one stopping rule (iterations, time, target score, no-improvement limit or a cancellable token).",
                paramName);
        }
    }

    public static void RequireSeeded(in Rng rng)
    {
        if (!rng.IsInitialised)
        {
            throw new ArgumentException("The supplied Rng is not seeded. Create it with new Rng(seed).", nameof(rng));
        }
    }

    public static int OrDefault(int value, int fallback) => value > 0 ? value : fallback;
}
