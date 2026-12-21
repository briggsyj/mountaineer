// Copyright (C) 2026 Mountaineer contributors
// SPDX-License-Identifier: LGPL-3.0-only

using System;

namespace Mountaineer.QualityTests;

/// <summary>
/// Minimise a rugged function on the integers −500..500: a bowl centred at 137 with a ripple that
/// creates a local minimum every 10 steps. The optimum, 0, is at x = 137.
/// </summary>
public struct RuggedLine : IRandomisable<int>, IEnumerableNeighbourhood<int>
{
    public const int Optimum = 137;

    public static double Score(int x)
    {
        var d = Math.Abs(x - Optimum);
        return d + (10 * (d % 10 == 0 ? 0 : 1));
    }

    public readonly double Evaluate(in int x) => Score(x);

    public readonly void Neighbour(in int current, ref int candidate, ref Rng rng) =>
        candidate = Math.Clamp(current + rng.NextInt(-3, 4), -500, 500);

    // Steps of ±1, ±2 and ±3: the same moves as the random neighbour, minus the null move.
    public readonly int NeighbourCount(in int current) => 6;

    public readonly void Neighbour(in int current, int index, ref int candidate) =>
        candidate = Math.Clamp(current + (index < 3 ? index - 3 : index - 2), -500, 500);

    public readonly void Copy(in int source, ref int destination) => destination = source;

    public readonly void Randomise(ref int state, ref Rng rng) => state = rng.NextInt(-500, 501);
}

/// <summary>
/// <see cref="RuggedLine"/> with delta evaluation, for <c>SimulatedAnnealing.RunIncremental</c>. It
/// draws moves from the same distribution, so its quality should track the full-evaluation run.
/// </summary>
public struct IncrementalRuggedLine : IIncrementalProblem<int>
{
    private int _pending;

    public readonly double Evaluate(in int x) => RuggedLine.Score(x);

    public readonly void Neighbour(in int current, ref int candidate, ref Rng rng) =>
        candidate = Math.Clamp(current + rng.NextInt(-3, 4), -500, 500);

    public readonly void Copy(in int source, ref int destination) => destination = source;

    public double ProposeMove(in int current, ref Rng rng)
    {
        _pending = Math.Clamp(current + rng.NextInt(-3, 4), -500, 500);
        return RuggedLine.Score(_pending) - RuggedLine.Score(current);
    }

    public readonly void ApplyMove(ref int state) => state = _pending;
}

/// <summary>
/// Minimise |x − 137| on the integers −500..500, from a random start. There are no local minima, so
/// this measures how fast a plain climb converges rather than whether it escapes.
/// </summary>
public struct SmoothLine : IRandomisable<int>, IEnumerableNeighbourhood<int>
{
    public readonly double Evaluate(in int x) => Math.Abs(x - RuggedLine.Optimum);

    public readonly void Neighbour(in int current, ref int candidate, ref Rng rng) =>
        candidate = Math.Clamp(current + rng.NextInt(-3, 4), -500, 500);

    public readonly int NeighbourCount(in int current) => 6;

    public readonly void Neighbour(in int current, int index, ref int candidate) =>
        candidate = Math.Clamp(current + (index < 3 ? index - 3 : index - 2), -500, 500);

    public readonly void Copy(in int source, ref int destination) => destination = source;

    public readonly void Randomise(ref int state, ref Rng rng) => state = rng.NextInt(-500, 501);

    /*
     * The start comes from its own stream, derived from the run's seed, so it does not share draws
     * with the algorithm's generator. Sharing them would correlate the start with the first moves.
     */
    public static int Start(ulong seed)
    {
        var rng = new Rng(~seed);
        var state = 0;
        default(SmoothLine).Randomise(ref state, ref rng);
        return state;
    }
}
