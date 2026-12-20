// Copyright (C) 2026 Mountaineer contributors
// SPDX-License-Identifier: LGPL-3.0-only

using Mountaineer.Static;

namespace Mountaineer;

// Static-problem overloads: the problem is named as a type argument instead of passed by ref.
public static partial class SimulatedAnnealing
{
    /// <summary>Runs simulated annealing on a static problem (see <see cref="IStaticProblem{TState}"/>) with the default cooling schedule.</summary>
    /// <typeparam name="TProblem">The static problem type.</typeparam>
    /// <typeparam name="TState">The state type.</typeparam>
    /// <param name="state">On entry, the starting state; on return, the best state found.</param>
    /// <param name="options">Run options.</param>
    /// <returns>The best score, counts and the reason the run stopped.</returns>
    public static SearchResult Run<TProblem, TState>(ref TState state, in AnnealingOptions options)
        where TProblem : struct, IStaticProblem<TState>
        where TState : struct
    {
        var problem = default(StaticProblemAdapter<TProblem, TState>);
        return Run(ref problem, ref state, options);
    }

    /// <inheritdoc cref="Run{TProblem, TState}(ref TState, in AnnealingOptions)"/>
    /// <typeparam name="TObserver">The observer type.</typeparam>
    /// <param name="observer">Receives progress; passed by reference so its results are visible after the run.</param>
    public static SearchResult Run<TProblem, TState, TObserver>(ref TState state, in AnnealingOptions options, ref TObserver observer)
        where TProblem : struct, IStaticProblem<TState>
        where TState : struct
        where TObserver : struct, ISearchObserver<TState>
    {
        var problem = default(StaticProblemAdapter<TProblem, TState>);
        return Run(ref problem, ref state, options, ref observer);
    }

    /// <summary>Runs simulated annealing on a static problem (see <see cref="IStaticProblem{TState}"/>) with the given cooling schedule.</summary>
    /// <typeparam name="TProblem">The static problem type.</typeparam>
    /// <typeparam name="TState">The state type.</typeparam>
    /// <typeparam name="TCooling">The cooling schedule type.</typeparam>
    /// <param name="state">On entry, the starting state; on return, the best state found.</param>
    /// <param name="cooling">The cooling schedule. The run works on its own copy.</param>
    /// <param name="options">Run options.</param>
    /// <returns>The best score, counts and the reason the run stopped.</returns>
    public static SearchResult Run<TProblem, TState, TCooling>(ref TState state, TCooling cooling, in AnnealingOptions options)
        where TProblem : struct, IStaticProblem<TState>
        where TState : struct
        where TCooling : struct, ICoolingSchedule
    {
        var problem = default(StaticProblemAdapter<TProblem, TState>);
        return Run(ref problem, ref state, cooling, options);
    }

    /// <inheritdoc cref="Run{TProblem, TState, TCooling}(ref TState, TCooling, in AnnealingOptions)"/>
    /// <typeparam name="TObserver">The observer type.</typeparam>
    /// <param name="observer">Receives progress; passed by reference so its results are visible after the run.</param>
    public static SearchResult Run<TProblem, TState, TCooling, TObserver>(ref TState state, TCooling cooling, in AnnealingOptions options, ref TObserver observer)
        where TProblem : struct, IStaticProblem<TState>
        where TState : struct
        where TCooling : struct, ICoolingSchedule
        where TObserver : struct, ISearchObserver<TState>
    {
        var problem = default(StaticProblemAdapter<TProblem, TState>);
        return Run(ref problem, ref state, cooling, options, ref observer);
    }

    /// <inheritdoc cref="Run{TProblem, TState, TCooling, TObserver}(ref TState, TCooling, in AnnealingOptions, ref TObserver)"/>
    /// <param name="rng">The random number generator to use and advance. The options' seed is ignored.</param>
    public static SearchResult Run<TProblem, TState, TCooling, TObserver>(ref TState state, TCooling cooling, in AnnealingOptions options, ref Rng rng, ref TObserver observer)
        where TProblem : struct, IStaticProblem<TState>
        where TState : struct
        where TCooling : struct, ICoolingSchedule
        where TObserver : struct, ISearchObserver<TState>
    {
        var problem = default(StaticProblemAdapter<TProblem, TState>);
        return Run(ref problem, ref state, cooling, options, ref rng, ref observer);
    }
}
