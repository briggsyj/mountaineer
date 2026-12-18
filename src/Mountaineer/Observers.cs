// Copyright (C) 2026 Mountaineer contributors
// SPDX-License-Identifier: LGPL-3.0-only

using System;

namespace Mountaineer;

/// <summary>
/// Receives progress during a run. Implement on a <c>struct</c> and pass it by <c>ref</c>: anything it
/// records is visible in the caller's variable after the run.
/// </summary>
/// <typeparam name="TState">The state type.</typeparam>
public interface ISearchObserver<TState>
    where TState : struct
{
    /// <summary>Called whenever the best score improves.</summary>
    /// <param name="best">The new best state. Copy it with the problem's <c>Copy</c> if you need to keep it.</param>
    /// <param name="score">The new best score.</param>
    /// <param name="iteration">The iteration that found it.</param>
    void OnImproved(in TState best, double score, long iteration);

    /// <summary>Called after each batch of iterations.</summary>
    /// <param name="progress">A snapshot of the run.</param>
    void OnBatch(in SearchProgress progress);
}

/// <summary>An observer that does nothing. The default; the JIT removes its calls entirely.</summary>
/// <typeparam name="TState">The state type.</typeparam>
public struct NullObserver<TState> : ISearchObserver<TState>
    where TState : struct
{
    /// <inheritdoc />
    public readonly void OnImproved(in TState best, double score, long iteration)
    {
    }

    /// <inheritdoc />
    public readonly void OnBatch(in SearchProgress progress)
    {
    }
}

/// <summary>A snapshot of a run, passed to <see cref="ISearchObserver{TState}.OnBatch"/>.</summary>
/// <param name="Iteration">Total iterations run so far.</param>
/// <param name="Evaluations">Total calls to <c>Evaluate</c> so far.</param>
/// <param name="Temperature">The temperature for the next batch (annealing), or <see cref="double.NaN"/> for hill climbing.</param>
/// <param name="AcceptanceRate">The share of moves accepted in the batch just finished.</param>
/// <param name="CurrentScore">The current state's score.</param>
/// <param name="BestScore">The best score so far.</param>
/// <param name="Elapsed">Wall-clock time since the run started.</param>
public readonly record struct SearchProgress(
    long Iteration,
    long Evaluations,
    double Temperature,
    double AcceptanceRate,
    double CurrentScore,
    double BestScore,
    TimeSpan Elapsed);

/// <summary>The outcome of a run. The best state is written to the caller's <c>ref</c> state, not held here.</summary>
/// <param name="BestScore">The best score found.</param>
/// <param name="Iterations">Iterations run, across all restarts.</param>
/// <param name="Evaluations">Calls to <c>Evaluate</c>, across all restarts.</param>
/// <param name="Elapsed">Wall-clock duration of the run.</param>
/// <param name="StopReason">The rule that stopped the run.</param>
/// <param name="RestartsCompleted">Climbs finished (random restart only; 0 otherwise).</param>
/// <param name="Objective">
/// The direction the run optimised in. Carried with the result so that consumers such as
/// Mountaineer.Testing judge success in the same direction as the run, rather than relying on
/// a second setting that can disagree with the options.
/// </param>
public readonly record struct SearchResult(
    double BestScore,
    long Iterations,
    long Evaluations,
    TimeSpan Elapsed,
    StopReason StopReason,
    int RestartsCompleted,
    Objective Objective = Objective.Minimise);
