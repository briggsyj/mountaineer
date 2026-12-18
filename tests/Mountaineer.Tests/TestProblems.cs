// Copyright (C) 2026 Mountaineer contributors
// SPDX-License-Identifier: LGPL-3.0-only

using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;

namespace Mountaineer.Tests;

[InlineArray(4)]
public struct Int4
{
    private int _element;
}

/// <summary>Inline (allocation-free) state: a point on a 4-D integer lattice.</summary>
public struct LatticeState
{
    public Int4 X;
}

/// <summary>
/// Minimise the squared distance to a target point. Neighbours move one coordinate by ±1.
/// Implements every capability, carries no buffers.
/// </summary>
public struct Lattice : IEnumerableNeighbourhood<LatticeState>, IRandomisable<LatticeState>
{
    public int Target;
    public int Range;

    public Lattice(int target, int range = 50)
    {
        Target = target;
        Range = range;
    }

    public readonly double Evaluate(in LatticeState state)
    {
        double sum = 0;
        for (var i = 0; i < 4; i++)
        {
            double d = state.X[i] - Target;
            sum += d * d;
        }

        return sum;
    }

    public readonly void Neighbour(in LatticeState current, ref LatticeState candidate, ref Rng rng)
    {
        candidate = current;
        candidate.X[rng.NextInt(4)] += rng.NextInt(2) == 0 ? -1 : 1;
    }

    public readonly void Copy(in LatticeState source, ref LatticeState destination) => destination = source;

    public readonly int NeighbourCount(in LatticeState current) => 8;

    public readonly void Neighbour(in LatticeState current, int index, ref LatticeState candidate)
    {
        candidate = current;
        candidate.X[index >> 1] += (index & 1) == 0 ? -1 : 1;
    }

    public readonly void Randomise(ref LatticeState state, ref Rng rng)
    {
        for (var i = 0; i < 4; i++)
        {
            state.X[i] = rng.NextInt(-Range, Range + 1);
        }
    }
}

/// <summary>Buffer-backed state: a bit string stored in an array allocated once.</summary>
public struct Bits
{
    public bool[] Values;
}

/// <summary>OneMax: the score is the number of set bits. Maximise it (or minimise for all zeros).</summary>
public struct OneMax : IEnumerableNeighbourhood<Bits>, IRandomisable<Bits>
{
    public int Length;
    public long CopyCalls;

    public OneMax(int length)
    {
        Length = length;
        CopyCalls = 0;
    }

    public Bits NewState() => new() { Values = new bool[Length] };

    public readonly double Evaluate(in Bits state)
    {
        var count = 0;
        foreach (var b in state.Values)
        {
            if (b)
            {
                count++;
            }
        }

        return count;
    }

    public readonly void Neighbour(in Bits current, ref Bits candidate, ref Rng rng)
    {
        Array.Copy(current.Values, candidate.Values, current.Values.Length);
        var i = rng.NextInt(current.Values.Length);
        candidate.Values[i] = !candidate.Values[i];
    }

    public void Copy(in Bits source, ref Bits destination)
    {
        CopyCalls++;
        destination.Values ??= new bool[source.Values.Length];
        Array.Copy(source.Values, destination.Values, source.Values.Length);
    }

    public readonly int NeighbourCount(in Bits current) => current.Values.Length;

    public readonly void Neighbour(in Bits current, int index, ref Bits candidate)
    {
        Array.Copy(current.Values, candidate.Values, current.Values.Length);
        candidate.Values[index] = !candidate.Values[index];
    }

    public readonly void Randomise(ref Bits state, ref Rng rng)
    {
        for (var i = 0; i < state.Values.Length; i++)
        {
            state.Values[i] = rng.NextInt(2) == 1;
        }
    }
}

/// <summary>Implements only <see cref="IProblem{TState}"/>, and counts evaluations in its own field.</summary>
public struct MinimalProblem : IProblem<int>
{
    public long Evaluations;

    public double Evaluate(in int state)
    {
        Evaluations++;
        return Math.Abs(state - 7);
    }

    public readonly void Neighbour(in int current, ref int candidate, ref Rng rng) =>
        candidate = current + (rng.NextInt(2) == 0 ? -1 : 1);

    public readonly void Copy(in int source, ref int destination) => destination = source;
}

/// <summary>Each neighbour is exactly one unit worse (when minimising). Used to measure SA acceptance.</summary>
public struct AlwaysWorse : IProblem<long>
{
    public readonly double Evaluate(in long state) => state;

    public readonly void Neighbour(in long current, ref long candidate, ref Rng rng) => candidate = current + 1;

    public readonly void Copy(in long source, ref long destination) => destination = source;
}

/// <summary>Neighbour moves to a fixed value; lets tests control what a single step proposes.</summary>
public struct FixedNeighbour : IProblem<double>
{
    public double Proposal;

    public readonly double Evaluate(in double state) => state;

    public readonly void Neighbour(in double current, ref double candidate, ref Rng rng) => candidate = Proposal;

    public readonly void Copy(in double source, ref double destination) => destination = source;
}

/// <summary>A known neighbourhood: neighbour i of any state has score Scores[i].</summary>
public struct KnownNeighbourhood : IEnumerableNeighbourhood<double>
{
    public double[] Scores;

    public readonly double Evaluate(in double state) => state;

    public readonly void Neighbour(in double current, ref double candidate, ref Rng rng) => candidate = Scores[rng.NextInt(Scores.Length)];

    public readonly void Copy(in double source, ref double destination) => destination = source;

    public readonly int NeighbourCount(in double current) => Scores.Length;

    public readonly void Neighbour(in double current, int index, ref double candidate) => candidate = Scores[index];
}

/// <summary>Randomise returns the next value from a fixed sequence; no neighbour ever improves.</summary>
public struct ScriptedStarts : IRandomisable<double>
{
    public double[] Starts;
    public int Next;

    public readonly double Evaluate(in double state) => state;

    public readonly void Neighbour(in double current, ref double candidate, ref Rng rng) => candidate = current + 1;

    public readonly void Copy(in double source, ref double destination) => destination = source;

    public void Randomise(ref double state, ref Rng rng) => state = Starts[Next++ % Starts.Length];
}

/// <summary>Counts callbacks and measures allocations between the first and last batch.</summary>
public struct CountingObserver<TState> : ISearchObserver<TState>
    where TState : struct
{
    public int Improvements;
    public int Batches;
    public double LastImprovedScore;
    public bool ScoresStrictlyImproved;
    public Objective Objective;
    public long FirstBatchBytes;
    public long LastBatchBytes;
    public double MinAcceptance;
    public double MaxAcceptance;
    public double LastTemperature;

    public static CountingObserver<TState> Create(Objective objective = Objective.Minimise) => new()
    {
        ScoresStrictlyImproved = true,
        Objective = objective,
        LastImprovedScore = objective == Objective.Minimise ? double.PositiveInfinity : double.NegativeInfinity,
        MinAcceptance = double.PositiveInfinity,
        MaxAcceptance = double.NegativeInfinity,
    };

    public void OnImproved(in TState best, double score, long iteration)
    {
        var better = Objective == Objective.Minimise ? score < LastImprovedScore : score > LastImprovedScore;
        ScoresStrictlyImproved &= better;
        LastImprovedScore = score;
        Improvements++;
    }

    public void OnBatch(in SearchProgress progress)
    {
        var bytes = GC.GetAllocatedBytesForCurrentThread();
        if (Batches == 0)
        {
            FirstBatchBytes = bytes;
        }

        LastBatchBytes = bytes;
        Batches++;
        MinAcceptance = Math.Min(MinAcceptance, progress.AcceptanceRate);
        MaxAcceptance = Math.Max(MaxAcceptance, progress.AcceptanceRate);
        LastTemperature = progress.Temperature;
    }
}

/// <summary>Constant temperature that records every acceptance rate it is given.</summary>
public struct RecordingCooling : ICoolingSchedule
{
    public RecordingCooling(List<double>? rates = null) => Rates = rates;

    public List<double>? Rates { get; }

    public readonly double Next(in CoolingStep step)
    {
        Rates?.Add(step.AcceptanceRate);
        return step.Temperature;
    }
}

/// <summary>
/// A neighbourhood far too large to scan in one go (100 million neighbours, none better).
/// Used to check that time limits and cancellation interrupt a scan part-way.
/// </summary>
public struct HugeNeighbourhood : IEnumerableNeighbourhood<long>, IRandomisable<long>
{
    public const int Width = 100_000_000;

    public readonly double Evaluate(in long state)
    {
        // A little work per evaluation so a full scan takes seconds, not milliseconds.
        var x = (double)state;
        for (var i = 0; i < 8; i++)
        {
            x = Math.Sqrt(x + i + 1.0);
        }

        return 1_000_000 + x * 0.0; // every state scores the same: nothing ever improves
    }

    public readonly void Neighbour(in long current, ref long candidate, ref Rng rng) => candidate = current + rng.NextInt(1_000);

    public readonly void Copy(in long source, ref long destination) => destination = source;

    public readonly int NeighbourCount(in long current) => Width;

    public readonly void Neighbour(in long current, int index, ref long candidate) => candidate = current + index;

    public readonly void Randomise(ref long state, ref Rng rng) => state = rng.NextInt(1_000);
}

/// <summary>Scores NaN for every odd state; even states score their distance from zero.</summary>
public struct NaNOnOdd : IEnumerableNeighbourhood<long>, IRandomisable<long>
{
    public readonly double Evaluate(in long state) => (state & 1) != 0 ? double.NaN : Math.Abs(state);

    public readonly void Neighbour(in long current, ref long candidate, ref Rng rng) => candidate = current + rng.NextInt(-2, 3);

    public readonly void Copy(in long source, ref long destination) => destination = source;

    public readonly int NeighbourCount(in long current) => 4;

    public readonly void Neighbour(in long current, int index, ref long candidate) =>
        candidate = current + index switch { 0 => -2, 1 => -1, 2 => 1, _ => 2 };

    public readonly void Randomise(ref long state, ref Rng rng) => state = 2 * rng.NextInt(-50, 51);
}

/// <summary>Cancels a token after a set number of evaluations, then counts the evaluations that follow.</summary>
public struct CancelsPartWay : IProblem<long>
{
    public System.Threading.CancellationTokenSource Source;
    public long CancelAfter;
    public long Evaluations;
    public long EvaluationsAfterCancel;

    public double Evaluate(in long state)
    {
        Evaluations++;
        if (Evaluations == CancelAfter)
        {
            Source.Cancel();
        }
        else if (Evaluations > CancelAfter)
        {
            EvaluationsAfterCancel++;
        }

        return 1_000_000; // nothing ever improves
    }

    public readonly void Neighbour(in long current, ref long candidate, ref Rng rng) => candidate = current + 1;

    public readonly void Copy(in long source, ref long destination) => destination = source;
}

/// <summary>
/// Weighted OneMax with delta evaluation: flipping bit i changes the score by ±Weights[i]. With
/// integer weights the deltas are exact, so an incremental run must follow the same path as a full one.
/// </summary>
public struct IncrementalOneMax : IIncrementalProblem<Bits>
{
    private readonly double[] _weights;
    private int _pending;

    public IncrementalOneMax(double[] weights)
    {
        _weights = weights;
        _pending = -1;
    }

    public long ApplyCalls { get; private set; }

    public readonly Bits NewState() => new() { Values = new bool[_weights.Length] };

    public readonly double Evaluate(in Bits state)
    {
        var sum = 0.0;
        for (var i = 0; i < _weights.Length; i++)
        {
            if (state.Values[i])
            {
                sum += _weights[i];
            }
        }

        return sum;
    }

    public readonly void Neighbour(in Bits current, ref Bits candidate, ref Rng rng)
    {
        Array.Copy(current.Values, candidate.Values, current.Values.Length);
        var i = rng.NextInt(current.Values.Length);
        candidate.Values[i] = !candidate.Values[i];
    }

    public readonly void Copy(in Bits source, ref Bits destination)
    {
        destination.Values ??= new bool[source.Values.Length];
        Array.Copy(source.Values, destination.Values, source.Values.Length);
    }

    public double ProposeMove(in Bits current, ref Rng rng)
    {
        _pending = rng.NextInt(current.Values.Length);
        return current.Values[_pending] ? -_weights[_pending] : _weights[_pending];
    }

    public void ApplyMove(ref Bits state)
    {
        ApplyCalls++;
        state.Values[_pending] = !state.Values[_pending];
    }
}
