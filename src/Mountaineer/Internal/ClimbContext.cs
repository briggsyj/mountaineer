// Copyright (C) 2026 Mountaineer contributors
// SPDX-License-Identifier: LGPL-3.0-only

using System.Runtime.CompilerServices;

namespace Mountaineer.Internal;

/// <summary>Mutable bookkeeping shared by the hill-climbing loops. Lives on the stack.</summary>
internal struct ClimbContext
{
    public StopTracker Overall;
    public StopTracker Local;
    public bool HasLocal;
    public double Sign;
    public int BatchSize;
    public long Start;

    public long Iterations;
    public long Evaluations;

    /// <summary>Best key across the whole run (all restarts).</summary>
    public double BestKey;
    public long LastGlobalImprovement;

    /// <summary>Set when the current climb beats <see cref="BestKey"/>.</summary>
    public bool ImprovedGlobal;
    public long LocalStart;
    public long LastLocalImprovement;

    public int BatchCount;
    public int BatchAccepted;

    public ClimbContext(in Stop overall, in Stop local, bool hasLocal, Objective objective, int batchSize, long start)
    {
        Sign = Run.Sign(objective);
        Overall = new StopTracker(overall, Sign, start);
        Local = new StopTracker(local, Sign, start);
        HasLocal = hasLocal;
        BatchSize = batchSize;
        Start = start;
        BestKey = double.PositiveInfinity;
    }

    public void BeginClimb()
    {
        LocalStart = Iterations;
        LastLocalImprovement = Iterations;
        ImprovedGlobal = false;
        if (HasLocal)
        {
            // Restart-level clock rules use the time since this climb started.
            Local.Restart(System.Diagnostics.Stopwatch.GetTimestamp(), Evaluations);
        }
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public bool ShouldStop(out StopReason reason, out bool local)
    {
        if (Overall.ShouldStop(Iterations, Iterations - LastGlobalImprovement, Evaluations, out reason))
        {
            local = false;
            return true;
        }

        if (HasLocal && Local.ShouldStop(Iterations - LocalStart, Iterations - LastLocalImprovement, Evaluations, out reason))
        {
            local = true;
            return true;
        }

        local = false;
        return false;
    }

    /// <summary>
    /// Checks only the time limit and cancellation. Used inside an iteration that evaluates many
    /// neighbours, so a wide neighbourhood cannot delay a stop by a whole iteration.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public bool ClockExpired(out StopReason reason, out bool local)
    {
        if (Overall.ClockExpired(Evaluations, out reason))
        {
            local = false;
            return true;
        }

        if (HasLocal && Local.ClockExpired(Evaluations, out reason))
        {
            local = true;
            return true;
        }

        local = false;
        return false;
    }

    /// <summary>Records a key reached by the current state. Returns true if a target was reached.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public bool Improved<TState, TObserver>(double key, in TState current, ref TObserver observer, out StopReason reason, out bool local)
        where TState : struct
        where TObserver : struct, ISearchObserver<TState>
    {
        LastLocalImprovement = Iterations;
        if (key < BestKey)
        {
            BestKey = key;
            LastGlobalImprovement = Iterations;
            ImprovedGlobal = true;
            observer.OnImproved(in current, Sign * key, Iterations);
        }

        if (Overall.TargetReached(key))
        {
            reason = StopReason.TargetScore;
            local = false;
            return true;
        }

        if (HasLocal && Local.TargetReached(key))
        {
            reason = StopReason.TargetScore;
            local = true;
            return true;
        }

        reason = StopReason.None;
        local = false;
        return false;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void EndIteration<TState, TObserver>(bool accepted, double currentKey, ref TObserver observer)
        where TState : struct
        where TObserver : struct, ISearchObserver<TState>
    {
        if (accepted)
        {
            BatchAccepted++;
        }

        if (++BatchCount >= BatchSize)
        {
            var progress = new SearchProgress(
                Iterations,
                Evaluations,
                double.NaN,
                (double)BatchAccepted / BatchCount,
                Sign * currentKey,
                Sign * BestKey,
                Run.Elapsed(Start));
            BatchCount = 0;
            BatchAccepted = 0;
            observer.OnBatch(in progress);
        }
    }
}
