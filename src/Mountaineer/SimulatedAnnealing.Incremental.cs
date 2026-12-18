// Copyright (C) 2026 Mountaineer contributors
// SPDX-License-Identifier: LGPL-3.0-only

using System;
using System.Diagnostics;
using Mountaineer.Internal;

namespace Mountaineer;

// Delta-evaluation overloads: the problem scores a move without applying it (IIncrementalProblem).
public static partial class SimulatedAnnealing
{
    /// <summary>
    /// Runs simulated annealing with delta evaluation and the default cooling schedule. Each iteration
    /// scores a move with <see cref="IIncrementalProblem{TState}.ProposeMove"/> and applies it only if
    /// it is accepted, so rejected moves cost no evaluation of the whole state and no copying.
    /// </summary>
    /// <typeparam name="TProblem">The problem type. Must implement <see cref="IIncrementalProblem{TState}"/>.</typeparam>
    /// <typeparam name="TState">The state type.</typeparam>
    /// <param name="problem">The problem, passed by reference so its data is never copied and it can remember the proposed move.</param>
    /// <param name="state">On entry, the starting state; on return, the best state found.</param>
    /// <param name="options">Run options. At least one stopping rule that ends the run is required.</param>
    /// <returns>The best score, counts and the reason the run stopped.</returns>
    /// <exception cref="ArgumentException">The options are invalid.</exception>
    /// <remarks>
    /// Summed deltas drift through floating-point rounding, so the current state is re-scored with
    /// <see cref="IProblem{TState}.Evaluate"/> once per batch and whenever it looks like a new best.
    /// The reported best score is therefore always an exact evaluation. Those extra evaluations are
    /// counted in <see cref="SearchResult.Evaluations"/>.
    /// </remarks>
    public static SearchResult RunIncremental<TProblem, TState>(ref TProblem problem, ref TState state, in AnnealingOptions options)
        where TProblem : struct, IIncrementalProblem<TState>
        where TState : struct
    {
        var observer = default(NullObserver<TState>);
        var rng = new Rng(options.Seed);
        return RunIncremental(ref problem, ref state, DefaultCooling(in options), options, ref rng, ref observer);
    }

    /// <inheritdoc cref="RunIncremental{TProblem, TState}(ref TProblem, ref TState, in AnnealingOptions)"/>
    /// <typeparam name="TObserver">The observer type.</typeparam>
    /// <param name="observer">Receives progress; passed by reference so its results are visible after the run.</param>
    public static SearchResult RunIncremental<TProblem, TState, TObserver>(ref TProblem problem, ref TState state, in AnnealingOptions options, ref TObserver observer)
        where TProblem : struct, IIncrementalProblem<TState>
        where TState : struct
        where TObserver : struct, ISearchObserver<TState>
    {
        var rng = new Rng(options.Seed);
        return RunIncremental(ref problem, ref state, DefaultCooling(in options), options, ref rng, ref observer);
    }

    /// <summary>Runs simulated annealing with delta evaluation and the given cooling schedule.</summary>
    /// <typeparam name="TProblem">The problem type. Must implement <see cref="IIncrementalProblem{TState}"/>.</typeparam>
    /// <typeparam name="TState">The state type.</typeparam>
    /// <typeparam name="TCooling">The cooling schedule type.</typeparam>
    /// <param name="problem">The problem, passed by reference so its data is never copied and it can remember the proposed move.</param>
    /// <param name="state">On entry, the starting state; on return, the best state found.</param>
    /// <param name="cooling">The cooling schedule. The run works on its own copy.</param>
    /// <param name="options">Run options. At least one stopping rule that ends the run is required.</param>
    /// <returns>The best score, counts and the reason the run stopped.</returns>
    /// <exception cref="ArgumentException">The options are invalid.</exception>
    public static SearchResult RunIncremental<TProblem, TState, TCooling>(ref TProblem problem, ref TState state, TCooling cooling, in AnnealingOptions options)
        where TProblem : struct, IIncrementalProblem<TState>
        where TState : struct
        where TCooling : struct, ICoolingSchedule
    {
        var observer = default(NullObserver<TState>);
        var rng = new Rng(options.Seed);
        return RunIncremental(ref problem, ref state, cooling, options, ref rng, ref observer);
    }

    /// <inheritdoc cref="RunIncremental{TProblem, TState, TCooling}(ref TProblem, ref TState, TCooling, in AnnealingOptions)"/>
    /// <typeparam name="TObserver">The observer type.</typeparam>
    /// <param name="observer">Receives progress; passed by reference so its results are visible after the run.</param>
    public static SearchResult RunIncremental<TProblem, TState, TCooling, TObserver>(ref TProblem problem, ref TState state, TCooling cooling, in AnnealingOptions options, ref TObserver observer)
        where TProblem : struct, IIncrementalProblem<TState>
        where TState : struct
        where TCooling : struct, ICoolingSchedule
        where TObserver : struct, ISearchObserver<TState>
    {
        var rng = new Rng(options.Seed);
        return RunIncremental(ref problem, ref state, cooling, options, ref rng, ref observer);
    }

    /// <inheritdoc cref="RunIncremental{TProblem, TState, TCooling, TObserver}(ref TProblem, ref TState, TCooling, in AnnealingOptions, ref TObserver)"/>
    /// <param name="rng">The random number generator to use and advance. <see cref="AnnealingOptions.Seed"/> is ignored.</param>
    public static SearchResult RunIncremental<TProblem, TState, TCooling, TObserver>(ref TProblem problem, ref TState state, TCooling cooling, in AnnealingOptions options, ref Rng rng, ref TObserver observer)
        where TProblem : struct, IIncrementalProblem<TState>
        where TState : struct
        where TCooling : struct, ICoolingSchedule
        where TObserver : struct, ISearchObserver<TState>
    {
        var batchSize = Validate(in options, in rng);
        var start = Stopwatch.GetTimestamp();
        var sign = Internal.Run.Sign(options.Objective);
        var stop = new StopTracker(options.Stop, sign, start);

        // One working state, created once. The caller's state holds the best.
        TState current = default;
        problem.Copy(in state, ref current);

        var currentKey = Internal.Run.Key(sign, problem.Evaluate(in current));
        var bestKey = currentKey;
        long iterations = 0, evaluations = 1, lastImprovement = 0;

        var initialTemperature = options.InitialTemperature;
        if (initialTemperature == 0.0)
        {
            var stats = default(DeltaStats);
            for (var i = 0; i < batchSize; i++)
            {
                stats.Add(sign * problem.ProposeMove(in current, ref rng));
            }

            evaluations += batchSize;
            initialTemperature = stats.Temperature(InitialAcceptance(in options));
        }

        var temperature = initialTemperature;
        var inverseTemperature = 1.0 / temperature;
        var batchCount = 0;
        var batchAccepted = 0;

        StopReason reason;
        if (stop.TargetReached(bestKey))
        {
            reason = StopReason.TargetScore;
        }
        else
        {
            while (!stop.ShouldStop(iterations, iterations - lastImprovement, evaluations, out reason))
            {
                // A NaN delta must be rejected, as a NaN score is in the full-evaluation loop.
                var delta = sign * problem.ProposeMove(in current, ref rng);
                evaluations++;
                iterations++;
                if (double.IsNaN(delta))
                {
                    delta = double.PositiveInfinity;
                }

                if (delta <= 0.0 || (temperature > 0.0 && rng.NextDouble() < Math.Exp(-delta * inverseTemperature)))
                {
                    problem.ApplyMove(ref current);
                    currentKey += delta;
                    batchAccepted++;

                    if (currentKey < bestKey)
                    {
                        /*
                         * Confirm with a full evaluation before trusting a new best: summed deltas
                         * drift, and a false best would both misreport the score and save a state
                         * that is not actually better. The best is saved eagerly, because the
                         * lazy scheme in the full-evaluation loop cannot undo a move that turns out
                         * not to be an improvement.
                         */
                        currentKey = Internal.Run.Key(sign, problem.Evaluate(in current));
                        evaluations++;
                        if (currentKey < bestKey)
                        {
                            bestKey = currentKey;
                            lastImprovement = iterations;
                            problem.Copy(in current, ref state);
                            observer.OnImproved(in current, sign * currentKey, iterations);
                            if (stop.TargetReached(currentKey))
                            {
                                reason = StopReason.TargetScore;
                                break;
                            }
                        }
                    }
                }

                if (++batchCount >= batchSize)
                {
                    // Re-anchor the running score so rounding error cannot build up across batches.
                    currentKey = Internal.Run.Key(sign, problem.Evaluate(in current));
                    evaluations++;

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

        return new SearchResult(sign * bestKey, iterations, evaluations, Internal.Run.Elapsed(start), reason, 0, options.Objective);
    }
}
