// Copyright (C) 2026 Mountaineer contributors
// SPDX-License-Identifier: LGPL-3.0-only

namespace Mountaineer;

/// <summary>
/// A problem defined as a type rather than an instance, using static abstract members. Suits problems
/// that carry no data of their own, such as Rastrigin, where everything lives in the state.
/// </summary>
/// <typeparam name="TState">The state type.</typeparam>
/// <remarks>
/// <para>Run it by naming the type: <c>SimulatedAnnealing.Run&lt;Rastrigin, RastriginState, GeometricCooling&gt;(ref best, options)</c>.</para>
/// <para>
/// Problems that need data, such as a distance matrix, should use the instance API
/// (<see cref="IProblem{TState}"/>) instead: data in static fields is shared by every run in the
/// process, so concurrent runs with different data are unsafe.
/// </para>
/// </remarks>
public interface IStaticProblem<TState>
    where TState : struct
{
    /// <inheritdoc cref="IProblem{TState}.Evaluate"/>
    static abstract double Evaluate(in TState state);

    /// <inheritdoc cref="IProblem{TState}.Neighbour"/>
    static abstract void Neighbour(in TState current, ref TState candidate, ref Rng rng);

    /// <inheritdoc cref="IProblem{TState}.Copy"/>
    static abstract void Copy(in TState source, ref TState destination);
}

/// <summary>A static problem whose neighbourhood can be enumerated. Required by steepest-ascent hill climbing.</summary>
/// <typeparam name="TState">The state type.</typeparam>
public interface IStaticEnumerableNeighbourhood<TState> : IStaticProblem<TState>
    where TState : struct
{
    /// <inheritdoc cref="IEnumerableNeighbourhood{TState}.NeighbourCount"/>
    static abstract int NeighbourCount(in TState current);

    /// <inheritdoc cref="IEnumerableNeighbourhood{TState}.Neighbour(in TState, int, ref TState)"/>
    static abstract void Neighbour(in TState current, int index, ref TState candidate);
}

/// <summary>A static problem that can produce random states. Required by random-restart hill climbing.</summary>
/// <typeparam name="TState">The state type.</typeparam>
public interface IStaticRandomisable<TState> : IStaticProblem<TState>
    where TState : struct
{
    /// <inheritdoc cref="IRandomisable{TState}.Randomise"/>
    static abstract void Randomise(ref TState state, ref Rng rng);
}
