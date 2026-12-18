// Copyright (C) 2026 Mountaineer contributors
// SPDX-License-Identifier: LGPL-3.0-only

using System;
using System.Diagnostics;
using Mountaineer.Internal;

namespace Mountaineer;

/// <summary>Simulated annealing with a struct cooling schedule.</summary>
/// <remarks>
/// <para>
/// A better or equal neighbour is always accepted. A worse one, by Δ, is accepted with probability
/// <c>exp(−Δ / T)</c>, where <c>T</c> is the current temperature. The temperature starts at
/// <see cref="AnnealingOptions.InitialTemperature"/> (estimated from the problem when 0) and is updated
/// once per batch through <see cref="ICoolingSchedule.Next"/>, with the batch's acceptance rate.
/// </para>
/// <para>
/// Every method takes the problem and the state by <c>ref</c>. On entry, <c>state</c> is the starting
/// state; on return it holds the best state found. The cooling schedule is optional: without one, the
/// run uses <see cref="GeometricCooling.Over"/> its iteration limit, or <see cref="DefaultAlpha"/> per
/// batch when it has none.
/// </para>
/// </remarks>
public static partial class SimulatedAnnealing
{
    /// <summary>
    /// The geometric cooling factor used when no schedule is given and the stopping rules have no
    /// iteration limit to spread the cooling over.
    /// </summary>
    public const double DefaultAlpha = 0.995;

    /// <summary>Runs simulated annealing with the default cooling schedule.</summary>
    /// <typeparam name="TProblem">The problem type.</typeparam>
    /// <typeparam name="TState">The state type.</typeparam>
    /// <param name="problem">The problem, passed by reference so its data is never copied.</param>
    /// <param name="state">On entry, the starting state; on return, the best state found.</param>
    /// <param name="options">Run options. At least one stopping rule that ends the run is required.</param>
    /// <returns>The best score, counts and the reason the run stopped.</returns>
    /// <exception cref="ArgumentException">The options are invalid.</exception>
    public static SearchResult Run<TProblem, TState>(ref TProblem problem, ref TState state, in AnnealingOptions options)
        where TProblem : struct, IProblem<TState>
        where TState : struct
    {
        var observer = default(NullObserver<TState>);
        var rng = new Rng(options.Seed);
        return Run(ref problem, ref state, DefaultCooling(in options), options, ref rng, ref observer);
    }

    /// <inheritdoc cref="Run{TProblem, TState}(ref TProblem, ref TState, in AnnealingOptions)"/>
    /// <typeparam name="TObserver">The observer type.</typeparam>
    /// <param name="observer">Receives progress; passed by reference so its results are visible after the run.</param>
    public static SearchResult Run<TProblem, TState, TObserver>(ref TProblem problem, ref TState state, in AnnealingOptions options, ref TObserver observer)
        where TProblem : struct, IProblem<TState>
        where TState : struct
        where TObserver : struct, ISearchObserver<TState>
    {
        var rng = new Rng(options.Seed);
        return Run(ref problem, ref state, DefaultCooling(in options), options, ref rng, ref observer);
    }

    /// <summary>Runs simulated annealing with the given cooling schedule.</summary>
    /// <typeparam name="TProblem">The problem type.</typeparam>
    /// <typeparam name="TState">The state type.</typeparam>
    /// <typeparam name="TCooling">The cooling schedule type.</typeparam>
    /// <param name="problem">The problem, passed by reference so its data is never copied.</param>
    /// <param name="state">On entry, the starting state; on return, the best state found.</param>
    /// <param name="cooling">The cooling schedule. The run works on its own copy.</param>
    /// <param name="options">Run options. At least one stopping rule that ends the run is required.</param>
    /// <returns>The best score, counts and the reason the run stopped.</returns>
    /// <exception cref="ArgumentException">The options are invalid.</exception>
    public static SearchResult Run<TProblem, TState, TCooling>(ref TProblem problem, ref TState state, TCooling cooling, in AnnealingOptions options)
        where TProblem : struct, IProblem<TState>
        where TState : struct
        where TCooling : struct, ICoolingSchedule
    {
        var observer = default(NullObserver<TState>);
        var rng = new Rng(options.Seed);
        return Run(ref problem, ref state, cooling, options, ref rng, ref observer);
    }

    /// <inheritdoc cref="Run{TProblem, TState, TCooling}(ref TProblem, ref TState, TCooling, in AnnealingOptions)"/>
    /// <typeparam name="TObserver">The observer type.</typeparam>
    /// <param name="observer">Receives progress; passed by reference so its results are visible after the run.</param>
    public static SearchResult Run<TProblem, TState, TCooling, TObserver>(ref TProblem problem, ref TState state, TCooling cooling, in AnnealingOptions options, ref TObserver observer)
        where TProblem : struct, IProblem<TState>
        where TState : struct
        where TCooling : struct, ICoolingSchedule
        where TObserver : struct, ISearchObserver<TState>
    {
        var rng = new Rng(options.Seed);
        return Run(ref problem, ref state, cooling, options, ref rng, ref observer);
    }

    /// <inheritdoc cref="Run{TProblem, TState, TCooling, TObserver}(ref TProblem, ref TState, TCooling, in AnnealingOptions, ref TObserver)"/>
    /// <param name="rng">The random number generator to use and advance. <see cref="AnnealingOptions.Seed"/> is ignored.</param>
    public static SearchResult Run<TProblem, TState, TCooling, TObserver>(ref TProblem problem, ref TState state, TCooling cooling, in AnnealingOptions options, ref Rng rng, ref TObserver observer)
        where TProblem : struct, IProblem<TState>
        where TState : struct
        where TCooling : struct, ICoolingSchedule
        where TObserver : struct, ISearchObserver<TState>
    {
        var batchSize = Validate(in options, in rng);
        var start = Stopwatch.GetTimestamp();
        var sign = Internal.Run.Sign(options.Objective);
        var stop = new StopTracker(options.Stop, sign, start);

        // Working states, created once. The caller's state holds the best.
        TState a = default, b = default;
        problem.Copy(in state, ref a);
        problem.Copy(in state, ref b);
        ref var current = ref a;
        ref var candidate = ref b;

        var currentKey = Internal.Run.Key(sign, problem.Evaluate(in current));
        var bestKey = currentKey;
        long iterations = 0, evaluations = 1, lastImprovement = 0;

        var initialTemperature = options.InitialTemperature;
        if (initialTemperature == 0.0)
        {
            var stats = default(DeltaStats);
            for (var i = 0; i < batchSize; i++)
            {
                problem.Neighbour(in current, ref candidate, ref rng);
                stats.Add(Internal.Run.Key(sign, problem.Evaluate(in candidate)) - currentKey);
            }

            evaluations += batchSize;
            initialTemperature = stats.Temperature(InitialAcceptance(in options));
        }

        var temperature = initialTemperature;
        var inverseTemperature = 1.0 / temperature;
        var batchCount = 0;
        var batchAccepted = 0;

        // Lazy best tracking: the best state stays in the working state that reached it, and is copied
        // into the caller's state only when the search is about to move away from it (and once at the
        // end). Improvements often come in streaks, so this copies far less than once per new best.
        var currentIsBest = true;
        var bestSaved = true; // the caller's state already holds the starting state

        StopReason reason;
        if (stop.TargetReached(bestKey))
        {
            reason = StopReason.TargetScore;
        }
        else
        {
            while (!stop.ShouldStop(iterations, iterations - lastImprovement, evaluations, out reason))
            {
                problem.Neighbour(in current, ref candidate, ref rng);
                var key = Internal.Run.Key(sign, problem.Evaluate(in candidate));
                evaluations++;
                iterations++;

                var delta = key - currentKey;
                if (delta <= 0.0 || (temperature > 0.0 && rng.NextDouble() < Math.Exp(-delta * inverseTemperature)))
                {
                    var newBest = key < bestKey;
                    if (!newBest && currentIsBest && !bestSaved)
                    {
                        problem.Copy(in current, ref state);
                        bestSaved = true;
                    }

                    ref var swap = ref current;
                    current = ref candidate;
                    candidate = ref swap;
                    currentKey = key;
                    currentIsBest = newBest;
                    batchAccepted++;

                    if (newBest)
                    {
                        bestKey = key;
                        bestSaved = false;
                        lastImprovement = iterations;
                        observer.OnImproved(in current, sign * key, iterations);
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
                    temperature = cooling.Next(new CoolingStep(temperature, initialTemperature, iterations, rate));
                    inverseTemperature = 1.0 / temperature;
                    batchCount = 0;
                    batchAccepted = 0;
                    var progress = new SearchProgress(
                        iterations, evaluations, temperature, rate, sign * currentKey, sign * bestKey, Internal.Run.Elapsed(start));
                    observer.OnBatch(in progress);
                }
            }
        }

        if (!bestSaved)
        {
            problem.Copy(in current, ref state);
        }

        return new SearchResult(sign * bestKey, iterations, evaluations, Internal.Run.Elapsed(start), reason, 0, options.Objective);
    }

    private static GeometricCooling DefaultCooling(in AnnealingOptions options) =>
        options.Stop.MaxIterations is { } limit and > 0
            ? GeometricCooling.Over(limit, Internal.Run.OrDefault(options.BatchSize, AnnealingOptions.DefaultBatchSize, nameof(options.BatchSize)))
            : new GeometricCooling(DefaultAlpha);

    private static int Validate(in AnnealingOptions options, in Rng rng)
    {
        Internal.Run.RequireRule(options.Stop, nameof(options));
        Internal.Run.RequireSeeded(rng);
        if (!(options.InitialTemperature >= 0.0) || double.IsInfinity(options.InitialTemperature))
        {
            throw new ArgumentOutOfRangeException(
                nameof(options), options.InitialTemperature,
                "InitialTemperature must be positive and finite, or 0 to estimate it from the problem.");
        }

        if (!(options.InitialAcceptance >= 0.0 && options.InitialAcceptance < 1.0))
        {
            throw new ArgumentOutOfRangeException(
                nameof(options), options.InitialAcceptance, "InitialAcceptance must be in (0, 1), or 0 for the default.");
        }

        return Internal.Run.OrDefault(options.BatchSize, AnnealingOptions.DefaultBatchSize, nameof(options.BatchSize));
    }

    private static double InitialAcceptance(in AnnealingOptions options) =>
        options.InitialAcceptance > 0.0 ? options.InitialAcceptance : AnnealingOptions.DefaultInitialAcceptance;
}

/*
 * Picks T0 so that the mean worsening move seen in a sample is accepted with probability p:
 * exp(−mean / T0) = p, so T0 = −mean / ln p. This is the usual Kirkpatrick-style estimate. If the
 * sample holds no worsening move (a plateau, or a start at a local optimum's rim) the mean absolute
 * change stands in, and if nothing changed at all, 1.0: any positive value is safe there, since
 * nothing would be rejected or accepted differently.
 */
internal struct DeltaStats
{
    private double _uphillSum;
    private double _absoluteSum;
    private int _uphill;
    private int _changed;

    public void Add(double delta)
    {
        // Infinite deltas come from NaN scores (ranked worst); they say nothing about the scale.
        if (!double.IsFinite(delta) || delta == 0.0)
        {
            return;
        }

        _changed++;
        _absoluteSum += Math.Abs(delta);
        if (delta > 0.0)
        {
            _uphill++;
            _uphillSum += delta;
        }
    }

    public readonly double Temperature(double acceptance)
    {
        var mean = _uphill > 0 ? _uphillSum / _uphill : _changed > 0 ? _absoluteSum / _changed : 1.0;
        return -mean / Math.Log(acceptance);
    }
}
