// Copyright (C) 2026 Mountaineer contributors
// SPDX-License-Identifier: LGPL-3.0-only

using Mountaineer.Static;

namespace Mountaineer;

// Static-problem overloads: the problem is named as a type argument instead of passed by ref.
public static partial class SimulatedAnnealing
{
    /// <summary>Runs simulated annealing on a static problem (see <see cref="IStaticProblem{TState}"/>).</summary>
    /// <typeparam name="TProblem">The static problem type.</typeparam>
    /// <typeparam name="TState">The state type.</typeparam>
    /// <typeparam name="TCooling">The cooling schedule type.</typeparam>
    /// <param name="state">On entry, the starting state; on return, the best state found.</param>
    /// <param name="options">Run options.</param>
    public static SearchResult Run<TProblem, TState, TCooling>(ref TState state, in AnnealingOptions<TCooling> options)
        where TProblem : struct, IStaticProblem<TState>
        where TState : struct
        where TCooling : struct, ICoolingSchedule
    {
        var problem = default(StaticProblemAdapter<TProblem, TState>);
        return Run(ref problem, ref state, options);
    }

    /// <inheritdoc cref="Run{TProblem, TState, TCooling}(ref TState, in AnnealingOptions{TCooling})"/>
    /// <typeparam name="TObserver">The observer type.</typeparam>
    /// <param name="observer">Receives progress; passed by reference so its results are visible after the run.</param>
    public static SearchResult Run<TProblem, TState, TCooling, TObserver>(ref TState state, in AnnealingOptions<TCooling> options, ref TObserver observer)
        where TProblem : struct, IStaticProblem<TState>
        where TState : struct
        where TCooling : struct, ICoolingSchedule
        where TObserver : struct, ISearchObserver<TState>
    {
        var problem = default(StaticProblemAdapter<TProblem, TState>);
        return Run(ref problem, ref state, options, ref observer);
    }

    /// <inheritdoc cref="Run{TProblem, TState, TCooling, TObserver}(ref TState, in AnnealingOptions{TCooling}, ref TObserver)"/>
    /// <param name="rng">The random number generator to use and advance. The options' seed is ignored.</param>
    public static SearchResult Run<TProblem, TState, TCooling, TObserver>(ref TState state, in AnnealingOptions<TCooling> options, ref Rng rng, ref TObserver observer)
        where TProblem : struct, IStaticProblem<TState>
        where TState : struct
        where TCooling : struct, ICoolingSchedule
        where TObserver : struct, ISearchObserver<TState>
    {
        var problem = default(StaticProblemAdapter<TProblem, TState>);
        return Run(ref problem, ref state, options, ref rng, ref observer);
    }
}
