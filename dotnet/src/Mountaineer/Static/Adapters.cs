// Copyright (C) 2026 Mountaineer contributors
// SPDX-License-Identifier: LGPL-3.0-only

using System.Runtime.CompilerServices;

namespace Mountaineer.Static;

// Zero-size structs that implement the instance contracts by forwarding to a static problem's members,
// so every algorithm is written once and serves both APIs. The JIT specialises each adapter for its
// problem type and inlines the forwarding calls.

/// <summary>Forwards <see cref="IProblem{TState}"/> to a static problem.</summary>
internal readonly struct StaticProblemAdapter<TProblem, TState> : IProblem<TState>
    where TProblem : struct, IStaticProblem<TState>
    where TState : struct
{
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public double Evaluate(in TState state) => TProblem.Evaluate(in state);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void Neighbour(in TState current, ref TState candidate, ref Rng rng) => TProblem.Neighbour(in current, ref candidate, ref rng);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void Copy(in TState source, ref TState destination) => TProblem.Copy(in source, ref destination);
}

/// <summary>Forwards <see cref="IEnumerableNeighbourhood{TState}"/> to a static problem.</summary>
internal readonly struct StaticEnumerableAdapter<TProblem, TState> : IEnumerableNeighbourhood<TState>
    where TProblem : struct, IStaticEnumerableNeighbourhood<TState>
    where TState : struct
{
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public double Evaluate(in TState state) => TProblem.Evaluate(in state);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void Neighbour(in TState current, ref TState candidate, ref Rng rng) => TProblem.Neighbour(in current, ref candidate, ref rng);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void Copy(in TState source, ref TState destination) => TProblem.Copy(in source, ref destination);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public int NeighbourCount(in TState current) => TProblem.NeighbourCount(in current);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void Neighbour(in TState current, int index, ref TState candidate) => TProblem.Neighbour(in current, index, ref candidate);
}

/// <summary>Forwards <see cref="IRandomisable{TState}"/> to a static problem.</summary>
internal readonly struct StaticRandomisableAdapter<TProblem, TState> : IRandomisable<TState>
    where TProblem : struct, IStaticRandomisable<TState>
    where TState : struct
{
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public double Evaluate(in TState state) => TProblem.Evaluate(in state);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void Neighbour(in TState current, ref TState candidate, ref Rng rng) => TProblem.Neighbour(in current, ref candidate, ref rng);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void Copy(in TState source, ref TState destination) => TProblem.Copy(in source, ref destination);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void Randomise(ref TState state, ref Rng rng) => TProblem.Randomise(ref state, ref rng);
}

/// <summary>Forwards both capabilities to a static problem, for random-restart steepest ascent.</summary>
internal readonly struct StaticFullAdapter<TProblem, TState> : IEnumerableNeighbourhood<TState>, IRandomisable<TState>
    where TProblem : struct, IStaticEnumerableNeighbourhood<TState>, IStaticRandomisable<TState>
    where TState : struct
{
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public double Evaluate(in TState state) => TProblem.Evaluate(in state);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void Neighbour(in TState current, ref TState candidate, ref Rng rng) => TProblem.Neighbour(in current, ref candidate, ref rng);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void Copy(in TState source, ref TState destination) => TProblem.Copy(in source, ref destination);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public int NeighbourCount(in TState current) => TProblem.NeighbourCount(in current);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void Neighbour(in TState current, int index, ref TState candidate) => TProblem.Neighbour(in current, index, ref candidate);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void Randomise(ref TState state, ref Rng rng) => TProblem.Randomise(ref state, ref rng);
}
