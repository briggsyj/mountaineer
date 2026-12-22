// Copyright (C) 2026 Mountaineer contributors
// SPDX-License-Identifier: LGPL-3.0-only

using System.Runtime.CompilerServices;

namespace Mountaineer.Internal;

/// <summary>
/// The hill-climbing inner loops. Each loop works on caller-owned working states, swapping
/// <c>ref</c> locals instead of copying, and leaves the final current state in <c>a</c>.
/// </summary>
internal static class Climbs
{
    public static StopReason FirstImprovement<TProblem, TState, TObserver>(
        ref TProblem problem,
        ref TState a,
        ref TState b,
        ref double currentKey,
        ref ClimbContext ctx,
        ref Rng rng,
        ref TObserver observer,
        out bool local)
        where TProblem : struct, IProblem<TState>
        where TState : struct
        where TObserver : struct, ISearchObserver<TState>
    {
        ref var current = ref a;
        ref var candidate = ref b;
        StopReason reason;

        while (!ctx.ShouldStop(out reason, out local))
        {
            problem.Neighbour(in current, ref candidate, ref rng);
            var key = Run.Key(ctx.Sign, problem.Evaluate(in candidate));
            ctx.Evaluations++;
            ctx.Iterations++;

            var accepted = key < currentKey;
            if (accepted)
            {
                ref var swap = ref current;
                current = ref candidate;
                candidate = ref swap;
                currentKey = key;
                if (ctx.Improved(key, in current, ref observer, out reason, out local))
                {
                    break;
                }
            }

            ctx.EndIteration<TState, TObserver>(accepted, currentKey, ref observer);
        }

        MoveInto(ref current, ref a);
        return reason;
    }

    public static StopReason Stochastic<TProblem, TState, TObserver>(
        ref TProblem problem,
        ref TState a,
        ref TState b,
        ref TState c,
        int samples,
        ref double currentKey,
        ref ClimbContext ctx,
        ref Rng rng,
        ref TObserver observer,
        out bool local)
        where TProblem : struct, IProblem<TState>
        where TState : struct
        where TObserver : struct, ISearchObserver<TState>
    {
        ref var current = ref a;
        ref var candidate = ref b;
        ref var chosen = ref c;
        StopReason reason;

        while (!ctx.ShouldStop(out reason, out local))
        {
            // Weighted reservoir sampling: among the better neighbours sampled this iteration,
            // each is chosen with probability proportional to its improvement.
            var totalWeight = 0.0;
            var chosenKey = 0.0;
            var interrupted = false;
            for (var i = 0; i < samples; i++)
            {
                if (i > 0 && ctx.ClockExpired(out reason, out local))
                {
                    interrupted = true;
                    break;
                }

                problem.Neighbour(in current, ref candidate, ref rng);
                var key = Run.Key(ctx.Sign, problem.Evaluate(in candidate));
                ctx.Evaluations++;
                var improvement = currentKey - key;
                if (improvement > 0.0)
                {
                    totalWeight += improvement;
                    if (rng.NextDouble() * totalWeight < improvement)
                    {
                        ref var swap = ref chosen;
                        chosen = ref candidate;
                        candidate = ref swap;
                        chosenKey = key;
                    }
                }
            }

            if (interrupted)
            {
                // The partial iteration is abandoned; the current state is untouched.
                break;
            }

            ctx.Iterations++;
            var accepted = totalWeight > 0.0;
            if (accepted)
            {
                ref var swap = ref current;
                current = ref chosen;
                chosen = ref swap;
                currentKey = chosenKey;
                if (ctx.Improved(chosenKey, in current, ref observer, out reason, out local))
                {
                    break;
                }
            }

            ctx.EndIteration<TState, TObserver>(accepted, currentKey, ref observer);
        }

        MoveInto(ref current, ref a);
        return reason;
    }

    public static StopReason SteepestAscent<TProblem, TState, TObserver>(
        ref TProblem problem,
        ref TState a,
        ref TState b,
        ref TState c,
        ref double currentKey,
        ref ClimbContext ctx,
        ref TObserver observer,
        out bool local)
        where TProblem : struct, IEnumerableNeighbourhood<TState>
        where TState : struct
        where TObserver : struct, ISearchObserver<TState>
    {
        ref var current = ref a;
        ref var candidate = ref b;
        ref var bestNeighbour = ref c;
        StopReason reason;

        while (!ctx.ShouldStop(out reason, out local))
        {
            var count = problem.NeighbourCount(in current);
            var bestKey = double.PositiveInfinity;
            var interrupted = false;
            for (var i = 0; i < count; i++)
            {
                if (i > 0 && ctx.ClockExpired(out reason, out local))
                {
                    interrupted = true;
                    break;
                }

                problem.Neighbour(in current, i, ref candidate);
                var key = Run.Key(ctx.Sign, problem.Evaluate(in candidate));
                ctx.Evaluations++;
                if (key < bestKey)
                {
                    ref var swap = ref bestNeighbour;
                    bestNeighbour = ref candidate;
                    candidate = ref swap;
                    bestKey = key;
                }
            }

            if (interrupted)
            {
                // The partial iteration is abandoned; the current state is untouched.
                break;
            }

            ctx.Iterations++;
            if (!(bestKey < currentKey))
            {
                reason = StopReason.LocalOptimum;
                local = true;
                ctx.EndIteration<TState, TObserver>(false, currentKey, ref observer);
                break;
            }

            ref var swapCurrent = ref current;
            current = ref bestNeighbour;
            bestNeighbour = ref swapCurrent;
            currentKey = bestKey;
            if (ctx.Improved(bestKey, in current, ref observer, out reason, out local))
            {
                break;
            }

            ctx.EndIteration<TState, TObserver>(true, currentKey, ref observer);
        }

        MoveInto(ref current, ref a);
        return reason;
    }

    /// <summary>Puts the value at <paramref name="current"/> into <paramref name="a"/> by swapping, never by deep copy.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static void MoveInto<TState>(ref TState current, ref TState a)
        where TState : struct
    {
        if (!Unsafe.AreSame(ref current, ref a))
        {
            (a, current) = (current, a);
        }
    }
}
