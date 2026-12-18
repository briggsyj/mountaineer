// Copyright (C) 2026 Mountaineer contributors
// SPDX-License-Identifier: LGPL-3.0-only

using System;
using System.Diagnostics;
using Mountaineer.Internal;

namespace Mountaineer;

/// <summary>Simulated annealing with a struct cooling schedule.</summary>
/// <remarks>
/// A better or equal neighbour is always accepted. A worse one, by Δ, is accepted with probability
/// <c>exp(−Δ / T)</c>, where <c>T</c> is the current temperature. The temperature is updated once per
/// batch through <see cref="ICoolingSchedule.Next"/>, with the batch's acceptance rate.
/// </remarks>
public static partial class SimulatedAnnealing
{
    private const int DefaultBatchSize = 100;

    /// <summary>Runs simulated annealing.</summary>
    /// <typeparam name="TProblem">The problem type.</typeparam>
    /// <typeparam name="TState">The state type.</typeparam>
    /// <typeparam name="TCooling">The cooling schedule type.</typeparam>
    /// <param name="problem">The problem, passed by reference so its data is never copied.</param>
    /// <param name="state">On entry, the starting state; on return, the best state found.</param>
    /// <param name="options">Run options. At least one stopping rule is required.</param>
    public static SearchResult Run<TProblem, TState, TCooling>(ref TProblem problem, ref TState state, in AnnealingOptions<TCooling> options)
        where TProblem : struct, IProblem<TState>
        where TState : struct
        where TCooling : struct, ICoolingSchedule
    {
        var observer = default(NullObserver<TState>);
        return Run(ref problem, ref state, options, ref observer);
    }

    /// <inheritdoc cref="Run{TProblem, TState, TCooling}(ref TProblem, ref TState, in AnnealingOptions{TCooling})"/>
    /// <typeparam name="TObserver">The observer type.</typeparam>
    /// <param name="observer">Receives progress; passed by reference so its results are visible after the run.</param>
    public static SearchResult Run<TProblem, TState, TCooling, TObserver>(ref TProblem problem, ref TState state, in AnnealingOptions<TCooling> options, ref TObserver observer)
        where TProblem : struct, IProblem<TState>
        where TState : struct
        where TCooling : struct, ICoolingSchedule
        where TObserver : struct, ISearchObserver<TState>
    {
        var rng = new Rng(options.Seed);
        return Run(ref problem, ref state, options, ref rng, ref observer);
    }

    /// <inheritdoc cref="Run{TProblem, TState, TCooling, TObserver}(ref TProblem, ref TState, in AnnealingOptions{TCooling}, ref TObserver)"/>
    /// <param name="rng">The random number generator to use and advance. <see cref="AnnealingOptions{TCooling}.Seed"/> is ignored.</param>
    public static SearchResult Run<TProblem, TState, TCooling, TObserver>(ref TProblem problem, ref TState state, in AnnealingOptions<TCooling> options, ref Rng rng, ref TObserver observer)
        where TProblem : struct, IProblem<TState>
        where TState : struct
        where TCooling : struct, ICoolingSchedule
        where TObserver : struct, ISearchObserver<TState>
    {
        Internal.Run.RequireRule(options.Stop, nameof(options));
        Internal.Run.RequireSeeded(rng);

        var start = Stopwatch.GetTimestamp();
        var sign = Internal.Run.Sign(options.Objective);
        var stop = new StopTracker(options.Stop, sign, start);
        var batchSize = Internal.Run.OrDefault(options.BatchSize, DefaultBatchSize);
        var cooling = options.Cooling;
        var temperature = cooling.InitialTemperature;

        // Working states, created once. The caller's state holds the best.
        TState a = default, b = default;
        problem.Copy(in state, ref a);
        problem.Copy(in state, ref b);
        ref var current = ref a;
        ref var candidate = ref b;

        var currentKey = sign * problem.Evaluate(in current);
        var bestKey = currentKey;
        long iterations = 0, evaluations = 1, lastImprovement = 0;
        var batchCount = 0;
        var batchAccepted = 0;
        var nextClockCheck = stop.HasClock ? 0 : long.MaxValue;

        StopReason reason;
        if (stop.TargetReached(bestKey))
        {
            reason = StopReason.TargetScore;
        }
        else
        {
            while (true)
            {
                if (stop.ShouldStop(iterations, iterations - lastImprovement, out reason))
                {
                    break;
                }

                if (evaluations >= nextClockCheck)
                {
                    nextClockCheck = evaluations + StopTracker.ClockInterval;
                    if (stop.CheckClock(out reason))
                    {
                        break;
                    }
                }

                problem.Neighbour(in current, ref candidate, ref rng);
                var key = sign * problem.Evaluate(in candidate);
                evaluations++;
                iterations++;

                var delta = key - currentKey;
                if (delta <= 0.0 || (temperature > 0.0 && rng.NextDouble() < Math.Exp(-delta / temperature)))
                {
                    ref var swap = ref current;
                    current = ref candidate;
                    candidate = ref swap;
                    currentKey = key;
                    batchAccepted++;

                    if (key < bestKey)
                    {
                        bestKey = key;
                        lastImprovement = iterations;
                        problem.Copy(in current, ref state);
                        observer.OnImproved(in state, sign * key, iterations);
                        if (stop.TargetReached(key))
                        {
                            reason = StopReason.TargetScore;
                            break;
                        }
                    }
                }

                if (++batchCount >= batchSize)
                {
                    var rate = (double)batchAccepted / batchCount;
                    temperature = cooling.Next(temperature, iterations, rate);
                    batchCount = 0;
                    batchAccepted = 0;
                    var progress = new SearchProgress(
                        iterations, evaluations, temperature, rate, sign * currentKey, sign * bestKey, Internal.Run.Elapsed(start));
                    observer.OnBatch(in progress);
                }
            }
        }

        return new SearchResult(sign * bestKey, iterations, evaluations, Internal.Run.Elapsed(start), reason, 0, options.Objective);
    }
}
