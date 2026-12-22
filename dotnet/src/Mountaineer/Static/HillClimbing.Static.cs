// Copyright (C) 2026 Mountaineer contributors
// SPDX-License-Identifier: LGPL-3.0-only

using Mountaineer.Static;

namespace Mountaineer;

// Static-problem overloads: the problem is named as a type argument instead of passed by ref.
public static partial class HillClimbing
{

    /// <summary>Runs first-improvement hill climbing on a static problem (see <see cref="IStaticProblem{TState}"/>).</summary>
    /// <typeparam name="TProblem">The static problem type.</typeparam>
    /// <typeparam name="TState">The state type.</typeparam>
    /// <param name="state">On entry, the starting state (or template); on return, the best state found.</param>
    /// <param name="options">Run options.</param>
    public static SearchResult FirstImprovement<TProblem, TState>(ref TState state, in ClimbOptions options)
        where TProblem : struct, IStaticProblem<TState>
        where TState : struct
    {
        var problem = default(StaticProblemAdapter<TProblem, TState>);
        return FirstImprovement(ref problem, ref state, options);
    }

    /// <inheritdoc cref="FirstImprovement{TProblem, TState}(ref TState, in ClimbOptions)"/>
    /// <typeparam name="TObserver">The observer type.</typeparam>
    /// <param name="observer">Receives progress; passed by reference so its results are visible after the run.</param>
    public static SearchResult FirstImprovement<TProblem, TState, TObserver>(ref TState state, in ClimbOptions options, ref TObserver observer)
        where TProblem : struct, IStaticProblem<TState>
        where TState : struct
        where TObserver : struct, ISearchObserver<TState>
    {
        var problem = default(StaticProblemAdapter<TProblem, TState>);
        return FirstImprovement(ref problem, ref state, options, ref observer);
    }

    /// <inheritdoc cref="FirstImprovement{TProblem, TState, TObserver}(ref TState, in ClimbOptions, ref TObserver)"/>
    /// <param name="rng">The random number generator to use and advance. The options' seed is ignored.</param>
    public static SearchResult FirstImprovement<TProblem, TState, TObserver>(ref TState state, in ClimbOptions options, ref Rng rng, ref TObserver observer)
        where TProblem : struct, IStaticProblem<TState>
        where TState : struct
        where TObserver : struct, ISearchObserver<TState>
    {
        var problem = default(StaticProblemAdapter<TProblem, TState>);
        return FirstImprovement(ref problem, ref state, options, ref rng, ref observer);
    }

    /// <summary>Runs stochastic hill climbing on a static problem (see <see cref="IStaticProblem{TState}"/>).</summary>
    /// <typeparam name="TProblem">The static problem type.</typeparam>
    /// <typeparam name="TState">The state type.</typeparam>
    /// <param name="state">On entry, the starting state (or template); on return, the best state found.</param>
    /// <param name="options">Run options.</param>
    public static SearchResult Stochastic<TProblem, TState>(ref TState state, in ClimbOptions options)
        where TProblem : struct, IStaticProblem<TState>
        where TState : struct
    {
        var problem = default(StaticProblemAdapter<TProblem, TState>);
        return Stochastic(ref problem, ref state, options);
    }

    /// <inheritdoc cref="Stochastic{TProblem, TState}(ref TState, in ClimbOptions)"/>
    /// <typeparam name="TObserver">The observer type.</typeparam>
    /// <param name="observer">Receives progress; passed by reference so its results are visible after the run.</param>
    public static SearchResult Stochastic<TProblem, TState, TObserver>(ref TState state, in ClimbOptions options, ref TObserver observer)
        where TProblem : struct, IStaticProblem<TState>
        where TState : struct
        where TObserver : struct, ISearchObserver<TState>
    {
        var problem = default(StaticProblemAdapter<TProblem, TState>);
        return Stochastic(ref problem, ref state, options, ref observer);
    }

    /// <inheritdoc cref="Stochastic{TProblem, TState, TObserver}(ref TState, in ClimbOptions, ref TObserver)"/>
    /// <param name="rng">The random number generator to use and advance. The options' seed is ignored.</param>
    public static SearchResult Stochastic<TProblem, TState, TObserver>(ref TState state, in ClimbOptions options, ref Rng rng, ref TObserver observer)
        where TProblem : struct, IStaticProblem<TState>
        where TState : struct
        where TObserver : struct, ISearchObserver<TState>
    {
        var problem = default(StaticProblemAdapter<TProblem, TState>);
        return Stochastic(ref problem, ref state, options, ref rng, ref observer);
    }

    /// <summary>Runs steepest-ascent hill climbing on a static problem (see <see cref="IStaticProblem{TState}"/>).</summary>
    /// <typeparam name="TProblem">The static problem type.</typeparam>
    /// <typeparam name="TState">The state type.</typeparam>
    /// <param name="state">On entry, the starting state (or template); on return, the best state found.</param>
    /// <param name="options">Run options.</param>
    public static SearchResult SteepestAscent<TProblem, TState>(ref TState state, in ClimbOptions options)
        where TProblem : struct, IStaticEnumerableNeighbourhood<TState>
        where TState : struct
    {
        var problem = default(StaticEnumerableAdapter<TProblem, TState>);
        return SteepestAscent(ref problem, ref state, options);
    }

    /// <inheritdoc cref="SteepestAscent{TProblem, TState}(ref TState, in ClimbOptions)"/>
    /// <typeparam name="TObserver">The observer type.</typeparam>
    /// <param name="observer">Receives progress; passed by reference so its results are visible after the run.</param>
    public static SearchResult SteepestAscent<TProblem, TState, TObserver>(ref TState state, in ClimbOptions options, ref TObserver observer)
        where TProblem : struct, IStaticEnumerableNeighbourhood<TState>
        where TState : struct
        where TObserver : struct, ISearchObserver<TState>
    {
        var problem = default(StaticEnumerableAdapter<TProblem, TState>);
        return SteepestAscent(ref problem, ref state, options, ref observer);
    }

    /// <inheritdoc cref="SteepestAscent{TProblem, TState, TObserver}(ref TState, in ClimbOptions, ref TObserver)"/>
    /// <param name="rng">The random number generator to use and advance. The options' seed is ignored.</param>
    public static SearchResult SteepestAscent<TProblem, TState, TObserver>(ref TState state, in ClimbOptions options, ref Rng rng, ref TObserver observer)
        where TProblem : struct, IStaticEnumerableNeighbourhood<TState>
        where TState : struct
        where TObserver : struct, ISearchObserver<TState>
    {
        var problem = default(StaticEnumerableAdapter<TProblem, TState>);
        return SteepestAscent(ref problem, ref state, options, ref rng, ref observer);
    }

    /// <summary>Runs random-restart hill climbing on a static problem (see <see cref="IStaticProblem{TState}"/>).</summary>
    /// <typeparam name="TProblem">The static problem type.</typeparam>
    /// <typeparam name="TState">The state type.</typeparam>
    /// <param name="state">On entry, the starting state (or template); on return, the best state found.</param>
    /// <param name="options">Run options.</param>
    public static SearchResult RandomRestart<TProblem, TState>(ref TState state, in RestartOptions options)
        where TProblem : struct, IStaticRandomisable<TState>
        where TState : struct
    {
        var problem = default(StaticRandomisableAdapter<TProblem, TState>);
        return RandomRestart(ref problem, ref state, options);
    }

    /// <inheritdoc cref="RandomRestart{TProblem, TState}(ref TState, in RestartOptions)"/>
    /// <typeparam name="TObserver">The observer type.</typeparam>
    /// <param name="observer">Receives progress; passed by reference so its results are visible after the run.</param>
    public static SearchResult RandomRestart<TProblem, TState, TObserver>(ref TState state, in RestartOptions options, ref TObserver observer)
        where TProblem : struct, IStaticRandomisable<TState>
        where TState : struct
        where TObserver : struct, ISearchObserver<TState>
    {
        var problem = default(StaticRandomisableAdapter<TProblem, TState>);
        return RandomRestart(ref problem, ref state, options, ref observer);
    }

    /// <inheritdoc cref="RandomRestart{TProblem, TState, TObserver}(ref TState, in RestartOptions, ref TObserver)"/>
    /// <param name="rng">The random number generator to use and advance. The options' seed is ignored.</param>
    public static SearchResult RandomRestart<TProblem, TState, TObserver>(ref TState state, in RestartOptions options, ref Rng rng, ref TObserver observer)
        where TProblem : struct, IStaticRandomisable<TState>
        where TState : struct
        where TObserver : struct, ISearchObserver<TState>
    {
        var problem = default(StaticRandomisableAdapter<TProblem, TState>);
        return RandomRestart(ref problem, ref state, options, ref rng, ref observer);
    }

    /// <summary>Runs random-restart steepest ascent on a static problem (see <see cref="IStaticProblem{TState}"/>).</summary>
    /// <typeparam name="TProblem">The static problem type.</typeparam>
    /// <typeparam name="TState">The state type.</typeparam>
    /// <param name="state">On entry, the starting state (or template); on return, the best state found.</param>
    /// <param name="options">Run options.</param>
    public static SearchResult RandomRestartSteepestAscent<TProblem, TState>(ref TState state, in RestartOptions options)
        where TProblem : struct, IStaticEnumerableNeighbourhood<TState>, IStaticRandomisable<TState>
        where TState : struct
    {
        var problem = default(StaticFullAdapter<TProblem, TState>);
        return RandomRestartSteepestAscent(ref problem, ref state, options);
    }

    /// <inheritdoc cref="RandomRestartSteepestAscent{TProblem, TState}(ref TState, in RestartOptions)"/>
    /// <typeparam name="TObserver">The observer type.</typeparam>
    /// <param name="observer">Receives progress; passed by reference so its results are visible after the run.</param>
    public static SearchResult RandomRestartSteepestAscent<TProblem, TState, TObserver>(ref TState state, in RestartOptions options, ref TObserver observer)
        where TProblem : struct, IStaticEnumerableNeighbourhood<TState>, IStaticRandomisable<TState>
        where TState : struct
        where TObserver : struct, ISearchObserver<TState>
    {
        var problem = default(StaticFullAdapter<TProblem, TState>);
        return RandomRestartSteepestAscent(ref problem, ref state, options, ref observer);
    }

    /// <inheritdoc cref="RandomRestartSteepestAscent{TProblem, TState, TObserver}(ref TState, in RestartOptions, ref TObserver)"/>
    /// <param name="rng">The random number generator to use and advance. The options' seed is ignored.</param>
    public static SearchResult RandomRestartSteepestAscent<TProblem, TState, TObserver>(ref TState state, in RestartOptions options, ref Rng rng, ref TObserver observer)
        where TProblem : struct, IStaticEnumerableNeighbourhood<TState>, IStaticRandomisable<TState>
        where TState : struct
        where TObserver : struct, ISearchObserver<TState>
    {
        var problem = default(StaticFullAdapter<TProblem, TState>);
        return RandomRestartSteepestAscent(ref problem, ref state, options, ref rng, ref observer);
    }
}
