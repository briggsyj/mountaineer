// Copyright (C) 2026 Mountaineer contributors
// SPDX-License-Identifier: LGPL-3.0-only

namespace Mountaineer;

/// <summary>
/// The minimal problem contract: score a state, propose a random neighbour, and copy states.
/// </summary>
/// <typeparam name="TState">The state (candidate solution) type. Must be a struct.</typeparam>
/// <remarks>
/// Implement this on a <c>struct</c>. Algorithms take the problem by <c>ref</c>, so problem data
/// (such as a distance matrix) is never copied.
/// </remarks>
public interface IProblem<TState>
    where TState : struct
{
    /// <summary>Scores a state. Whether lower or higher is better is set by the options' <see cref="Objective"/>.</summary>
    /// <param name="state">The state to score.</param>
    /// <returns>The objective value. <see cref="double.NaN"/> is treated as the worst possible score, so a
    /// state that scores NaN is never accepted as an improvement.</returns>
    double Evaluate(in TState state);

    /// <summary>Writes a random neighbour of <paramref name="current"/> into <paramref name="candidate"/>.</summary>
    /// <param name="current">The state to move from. Must not be modified.</param>
    /// <param name="candidate">The working state to overwrite with the neighbour. It already holds storage
    /// created by <see cref="Copy"/>, so buffer-backed states can write into it without allocating.</param>
    /// <param name="rng">The run's random number generator.</param>
    void Neighbour(in TState current, ref TState candidate, ref Rng rng);

    /// <summary>Copies one state into another.</summary>
    /// <param name="source">The state to copy.</param>
    /// <param name="destination">The state to overwrite.</param>
    /// <remarks>
    /// States that own a buffer must copy into <paramref name="destination"/>'s existing buffer. If the
    /// destination has no buffer yet (it is <c>default</c>), allocate one: algorithms do this only at
    /// start-up, when they create their working states.
    /// </remarks>
    void Copy(in TState source, ref TState destination);
}

/// <summary>A problem whose neighbourhood can be enumerated. Required by steepest-ascent hill climbing.</summary>
/// <typeparam name="TState">The state type.</typeparam>
public interface IEnumerableNeighbourhood<TState> : IProblem<TState>
    where TState : struct
{
    /// <summary>Returns how many neighbours <paramref name="current"/> has.</summary>
    /// <param name="current">The state whose neighbourhood is enumerated.</param>
    int NeighbourCount(in TState current);

    /// <summary>Writes neighbour number <paramref name="index"/> of <paramref name="current"/> into <paramref name="candidate"/>.</summary>
    /// <param name="current">The state to move from. Must not be modified.</param>
    /// <param name="index">The neighbour's index, from 0 to <see cref="NeighbourCount"/> − 1.</param>
    /// <param name="candidate">The working state to overwrite.</param>
    void Neighbour(in TState current, int index, ref TState candidate);
}

/// <summary>A problem that can produce random states. Required by random-restart hill climbing.</summary>
/// <typeparam name="TState">The state type.</typeparam>
public interface IRandomisable<TState> : IProblem<TState>
    where TState : struct
{
    /// <summary>Overwrites <paramref name="state"/> with a random state, reusing its storage.</summary>
    /// <param name="state">The working state to overwrite.</param>
    /// <param name="rng">The run's random number generator.</param>
    void Randomise(ref TState state, ref Rng rng);
}

/// <summary>
/// A problem that can score a move without applying it (delta evaluation). Used by
/// <see cref="SimulatedAnnealing.RunIncremental{TProblem, TState}(ref TProblem, ref TState, in AnnealingOptions)"/>.
/// </summary>
/// <typeparam name="TState">The state type.</typeparam>
/// <remarks>
/// <para>
/// Many neighbourhoods change a state only a little: a 2-opt move reverses one segment of a tour, a
/// bit-flip changes one variable. Scoring that change directly is often O(1) where a full
/// <see cref="IProblem{TState}.Evaluate"/> is O(n), and a rejected move then costs no copying at all,
/// because the state is only touched when a move is accepted.
/// </para>
/// <para>
/// The problem remembers the move between <see cref="ProposeMove"/> and <see cref="ApplyMove"/>, which
/// is why algorithms pass it by <c>ref</c>. Keeping the move inside the problem, rather than as a
/// separate generic move type, lets C# infer every type argument at the call site.
/// </para>
/// </remarks>
public interface IIncrementalProblem<TState> : IProblem<TState>
    where TState : struct
{
    /// <summary>
    /// Picks a random move from <paramref name="current"/>, remembers it, and returns how much the score
    /// would change if it were applied (new score − current score).
    /// </summary>
    /// <param name="current">The state to move from. Must not be modified.</param>
    /// <param name="rng">The run's random number generator.</param>
    /// <returns>The score change. Its sign follows the raw score, whatever the objective.</returns>
    double ProposeMove(in TState current, ref Rng rng);

    /// <summary>Applies the move most recently returned by <see cref="ProposeMove"/>.</summary>
    /// <param name="state">The state the move was proposed from, to update in place.</param>
    void ApplyMove(ref TState state);
}
