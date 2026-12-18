// Copyright (C) 2026 Mountaineer contributors
// SPDX-License-Identifier: LGPL-3.0-only

using System.Diagnostics;
using Mountaineer.Internal;

namespace Mountaineer;

/// <summary>Hill-climbing algorithms: first-improvement, stochastic, steepest-ascent and random-restart.</summary>
/// <remarks>
/// <para>
/// Every method takes the problem and the state by <c>ref</c>. On entry, <c>state</c> is the starting
/// state (random restart uses it only as a template for working storage). On return it holds the best
/// state found. Working states are created once, at start-up, through the problem's <c>Copy</c>.
/// </para>
/// <para>Each method has three overloads: seeded from the options, with an observer, and with a caller-supplied <see cref="Rng"/>.</para>
/// </remarks>
public static partial class HillClimbing
{
    private const int DefaultBatchSize = 1_000;
    private const int DefaultStochasticSamples = 8;
    private const int DefaultRestarts = 10;

    // ---------------------------------------------------------------- First improvement

    /// <summary>First-improvement hill climbing: moves to the first random neighbour that is better than the current state.</summary>
    /// <typeparam name="TProblem">The problem type.</typeparam>
    /// <typeparam name="TState">The state type.</typeparam>
    /// <param name="problem">The problem, passed by reference so its data is never copied.</param>
    /// <param name="state">On entry, the starting state; on return, the best state found.</param>
    /// <param name="options">Run options. At least one stopping rule is required.</param>
    public static SearchResult FirstImprovement<TProblem, TState>(ref TProblem problem, ref TState state, in ClimbOptions options)
        where TProblem : struct, IProblem<TState>
        where TState : struct
    {
        var observer = default(NullObserver<TState>);
        return FirstImprovement(ref problem, ref state, options, ref observer);
    }

    /// <inheritdoc cref="FirstImprovement{TProblem, TState}(ref TProblem, ref TState, in ClimbOptions)"/>
    /// <typeparam name="TObserver">The observer type.</typeparam>
    /// <param name="observer">Receives progress; passed by reference so its results are visible after the run.</param>
    public static SearchResult FirstImprovement<TProblem, TState, TObserver>(ref TProblem problem, ref TState state, in ClimbOptions options, ref TObserver observer)
        where TProblem : struct, IProblem<TState>
        where TState : struct
        where TObserver : struct, ISearchObserver<TState>
    {
        var rng = new Rng(options.Seed);
        return FirstImprovement(ref problem, ref state, options, ref rng, ref observer);
    }

    /// <inheritdoc cref="FirstImprovement{TProblem, TState, TObserver}(ref TProblem, ref TState, in ClimbOptions, ref TObserver)"/>
    /// <param name="rng">The random number generator to use and advance. <see cref="ClimbOptions.Seed"/> is ignored.</param>
    public static SearchResult FirstImprovement<TProblem, TState, TObserver>(ref TProblem problem, ref TState state, in ClimbOptions options, ref Rng rng, ref TObserver observer)
        where TProblem : struct, IProblem<TState>
        where TState : struct
        where TObserver : struct, ISearchObserver<TState>
    {
        Run.RequireRule(options.Stop, nameof(options));
        Run.RequireSeeded(rng);
        var start = Stopwatch.GetTimestamp();
        var ctx = new ClimbContext(options.Stop, default, false, options.Objective, Run.OrDefault(options.BatchSize, DefaultBatchSize), start);

        TState a = default, b = default;
        problem.Copy(in state, ref a);
        problem.Copy(in state, ref b);

        var key = Begin(ref problem, in a, ref ctx);
        var reason = ctx.Overall.TargetReached(key)
            ? StopReason.TargetScore
            : Climbs.FirstImprovement(ref problem, ref a, ref b, ref key, ref ctx, ref rng, ref observer, out _);

        problem.Copy(in a, ref state);
        return Finish(in ctx, reason, 0);
    }

    // ---------------------------------------------------------------- Stochastic

    /// <summary>
    /// Stochastic hill climbing: each iteration samples <see cref="ClimbOptions.StochasticSamples"/> random
    /// neighbours and moves to one of the better ones, chosen with probability proportional to how much better it is.
    /// </summary>
    /// <typeparam name="TProblem">The problem type.</typeparam>
    /// <typeparam name="TState">The state type.</typeparam>
    /// <param name="problem">The problem, passed by reference so its data is never copied.</param>
    /// <param name="state">On entry, the starting state; on return, the best state found.</param>
    /// <param name="options">Run options. At least one stopping rule is required.</param>
    public static SearchResult Stochastic<TProblem, TState>(ref TProblem problem, ref TState state, in ClimbOptions options)
        where TProblem : struct, IProblem<TState>
        where TState : struct
    {
        var observer = default(NullObserver<TState>);
        return Stochastic(ref problem, ref state, options, ref observer);
    }

    /// <inheritdoc cref="Stochastic{TProblem, TState}(ref TProblem, ref TState, in ClimbOptions)"/>
    /// <typeparam name="TObserver">The observer type.</typeparam>
    /// <param name="observer">Receives progress; passed by reference so its results are visible after the run.</param>
    public static SearchResult Stochastic<TProblem, TState, TObserver>(ref TProblem problem, ref TState state, in ClimbOptions options, ref TObserver observer)
        where TProblem : struct, IProblem<TState>
        where TState : struct
        where TObserver : struct, ISearchObserver<TState>
    {
        var rng = new Rng(options.Seed);
        return Stochastic(ref problem, ref state, options, ref rng, ref observer);
    }

    /// <inheritdoc cref="Stochastic{TProblem, TState, TObserver}(ref TProblem, ref TState, in ClimbOptions, ref TObserver)"/>
    /// <param name="rng">The random number generator to use and advance. <see cref="ClimbOptions.Seed"/> is ignored.</param>
    public static SearchResult Stochastic<TProblem, TState, TObserver>(ref TProblem problem, ref TState state, in ClimbOptions options, ref Rng rng, ref TObserver observer)
        where TProblem : struct, IProblem<TState>
        where TState : struct
        where TObserver : struct, ISearchObserver<TState>
    {
        Run.RequireRule(options.Stop, nameof(options));
        Run.RequireSeeded(rng);
        var start = Stopwatch.GetTimestamp();
        var ctx = new ClimbContext(options.Stop, default, false, options.Objective, Run.OrDefault(options.BatchSize, DefaultBatchSize), start);
        var samples = Run.OrDefault(options.StochasticSamples, DefaultStochasticSamples);

        TState a = default, b = default, c = default;
        problem.Copy(in state, ref a);
        problem.Copy(in state, ref b);
        problem.Copy(in state, ref c);

        var key = Begin(ref problem, in a, ref ctx);
        var reason = ctx.Overall.TargetReached(key)
            ? StopReason.TargetScore
            : Climbs.Stochastic(ref problem, ref a, ref b, ref c, samples, ref key, ref ctx, ref rng, ref observer, out _);

        problem.Copy(in a, ref state);
        return Finish(in ctx, reason, 0);
    }

    // ---------------------------------------------------------------- Steepest ascent

    /// <summary>
    /// Steepest-ascent hill climbing: each iteration evaluates every neighbour and moves to the best one.
    /// Stops with <see cref="StopReason.LocalOptimum"/> when no neighbour is better.
    /// </summary>
    /// <typeparam name="TProblem">The problem type. Must implement <see cref="IEnumerableNeighbourhood{TState}"/>.</typeparam>
    /// <typeparam name="TState">The state type.</typeparam>
    /// <param name="problem">The problem, passed by reference so its data is never copied.</param>
    /// <param name="state">On entry, the starting state; on return, the best state found.</param>
    /// <param name="options">Run options. Stopping rules are optional.</param>
    public static SearchResult SteepestAscent<TProblem, TState>(ref TProblem problem, ref TState state, in ClimbOptions options)
        where TProblem : struct, IEnumerableNeighbourhood<TState>
        where TState : struct
    {
        var observer = default(NullObserver<TState>);
        return SteepestAscent(ref problem, ref state, options, ref observer);
    }

    /// <inheritdoc cref="SteepestAscent{TProblem, TState}(ref TProblem, ref TState, in ClimbOptions)"/>
    /// <typeparam name="TObserver">The observer type.</typeparam>
    /// <param name="observer">Receives progress; passed by reference so its results are visible after the run.</param>
    public static SearchResult SteepestAscent<TProblem, TState, TObserver>(ref TProblem problem, ref TState state, in ClimbOptions options, ref TObserver observer)
        where TProblem : struct, IEnumerableNeighbourhood<TState>
        where TState : struct
        where TObserver : struct, ISearchObserver<TState>
    {
        var start = Stopwatch.GetTimestamp();
        var ctx = new ClimbContext(options.Stop, default, false, options.Objective, Run.OrDefault(options.BatchSize, DefaultBatchSize), start);

        TState a = default, b = default, c = default;
        problem.Copy(in state, ref a);
        problem.Copy(in state, ref b);
        problem.Copy(in state, ref c);

        var key = Begin(ref problem, in a, ref ctx);
        var reason = ctx.Overall.TargetReached(key)
            ? StopReason.TargetScore
            : Climbs.SteepestAscent(ref problem, ref a, ref b, ref c, ref key, ref ctx, ref observer, out _);

        problem.Copy(in a, ref state);
        return Finish(in ctx, reason, 0);
    }

    /// <inheritdoc cref="SteepestAscent{TProblem, TState, TObserver}(ref TProblem, ref TState, in ClimbOptions, ref TObserver)"/>
    /// <param name="rng">Accepted for symmetry with the other variants. Steepest ascent is deterministic and does not use it.</param>
    public static SearchResult SteepestAscent<TProblem, TState, TObserver>(ref TProblem problem, ref TState state, in ClimbOptions options, ref Rng rng, ref TObserver observer)
        where TProblem : struct, IEnumerableNeighbourhood<TState>
        where TState : struct
        where TObserver : struct, ISearchObserver<TState> =>
        SteepestAscent(ref problem, ref state, options, ref observer);

    // ---------------------------------------------------------------- Random restart

    /// <summary>
    /// Random-restart hill climbing: runs <see cref="RestartOptions.Restarts"/> first-improvement climbs, each from a
    /// randomised start, and keeps the overall best.
    /// </summary>
    /// <typeparam name="TProblem">The problem type. Must implement <see cref="IRandomisable{TState}"/>.</typeparam>
    /// <typeparam name="TState">The state type.</typeparam>
    /// <param name="problem">The problem, passed by reference so its data is never copied.</param>
    /// <param name="state">On entry, a template for working storage; on return, the best state across all restarts.</param>
    /// <param name="options">Run options. <see cref="RestartOptions.RestartStop"/> needs at least one rule.</param>
    public static SearchResult RandomRestart<TProblem, TState>(ref TProblem problem, ref TState state, in RestartOptions options)
        where TProblem : struct, IRandomisable<TState>
        where TState : struct
    {
        var observer = default(NullObserver<TState>);
        return RandomRestart(ref problem, ref state, options, ref observer);
    }

    /// <inheritdoc cref="RandomRestart{TProblem, TState}(ref TProblem, ref TState, in RestartOptions)"/>
    /// <typeparam name="TObserver">The observer type.</typeparam>
    /// <param name="observer">Receives progress; passed by reference so its results are visible after the run.</param>
    public static SearchResult RandomRestart<TProblem, TState, TObserver>(ref TProblem problem, ref TState state, in RestartOptions options, ref TObserver observer)
        where TProblem : struct, IRandomisable<TState>
        where TState : struct
        where TObserver : struct, ISearchObserver<TState>
    {
        var rng = new Rng(options.Seed);
        return RandomRestart(ref problem, ref state, options, ref rng, ref observer);
    }

    /// <inheritdoc cref="RandomRestart{TProblem, TState, TObserver}(ref TProblem, ref TState, in RestartOptions, ref TObserver)"/>
    /// <param name="rng">The random number generator to use and advance. <see cref="RestartOptions.Seed"/> is ignored.</param>
    public static SearchResult RandomRestart<TProblem, TState, TObserver>(ref TProblem problem, ref TState state, in RestartOptions options, ref Rng rng, ref TObserver observer)
        where TProblem : struct, IRandomisable<TState>
        where TState : struct
        where TObserver : struct, ISearchObserver<TState>
    {
        Run.RequireRule(options.RestartStop, nameof(options));
        Run.RequireSeeded(rng);
        var start = Stopwatch.GetTimestamp();
        var ctx = new ClimbContext(options.Stop, options.RestartStop, true, options.Objective, Run.OrDefault(options.BatchSize, DefaultBatchSize), start);
        var restarts = Run.OrDefault(options.Restarts, DefaultRestarts);

        TState a = default, b = default;
        problem.Copy(in state, ref a);
        problem.Copy(in state, ref b);

        var completed = 0;
        var reason = StopReason.RestartsCompleted;
        while (completed < restarts)
        {
            ctx.BeginClimb();
            problem.Randomise(ref a, ref rng);
            var key = ctx.Sign * problem.Evaluate(in a);
            ctx.Evaluations++;

            StopReason climbReason;
            bool local;
            if (!ctx.Improved(key, in a, ref observer, out climbReason, out local))
            {
                climbReason = Climbs.FirstImprovement(ref problem, ref a, ref b, ref key, ref ctx, ref rng, ref observer, out local);
            }

            completed++;
            if (ctx.ImprovedGlobal)
            {
                problem.Copy(in a, ref state);
            }

            if (!local)
            {
                reason = climbReason;
                break;
            }
        }

        return Finish(in ctx, reason, completed);
    }

    /// <summary>
    /// Random-restart steepest ascent: runs <see cref="RestartOptions.Restarts"/> steepest-ascent climbs, each from a
    /// randomised start and each ending at a local optimum (or a per-restart rule), and keeps the overall best.
    /// </summary>
    /// <typeparam name="TProblem">The problem type. Must implement both <see cref="IEnumerableNeighbourhood{TState}"/> and <see cref="IRandomisable{TState}"/>.</typeparam>
    /// <typeparam name="TState">The state type.</typeparam>
    /// <param name="problem">The problem, passed by reference so its data is never copied.</param>
    /// <param name="state">On entry, a template for working storage; on return, the best state across all restarts.</param>
    /// <param name="options">Run options. Stopping rules are optional.</param>
    public static SearchResult RandomRestartSteepestAscent<TProblem, TState>(ref TProblem problem, ref TState state, in RestartOptions options)
        where TProblem : struct, IEnumerableNeighbourhood<TState>, IRandomisable<TState>
        where TState : struct
    {
        var observer = default(NullObserver<TState>);
        return RandomRestartSteepestAscent(ref problem, ref state, options, ref observer);
    }

    /// <inheritdoc cref="RandomRestartSteepestAscent{TProblem, TState}(ref TProblem, ref TState, in RestartOptions)"/>
    /// <typeparam name="TObserver">The observer type.</typeparam>
    /// <param name="observer">Receives progress; passed by reference so its results are visible after the run.</param>
    public static SearchResult RandomRestartSteepestAscent<TProblem, TState, TObserver>(ref TProblem problem, ref TState state, in RestartOptions options, ref TObserver observer)
        where TProblem : struct, IEnumerableNeighbourhood<TState>, IRandomisable<TState>
        where TState : struct
        where TObserver : struct, ISearchObserver<TState>
    {
        var rng = new Rng(options.Seed);
        return RandomRestartSteepestAscent(ref problem, ref state, options, ref rng, ref observer);
    }

    /// <inheritdoc cref="RandomRestartSteepestAscent{TProblem, TState, TObserver}(ref TProblem, ref TState, in RestartOptions, ref TObserver)"/>
    /// <param name="rng">The random number generator to use and advance. <see cref="RestartOptions.Seed"/> is ignored.</param>
    public static SearchResult RandomRestartSteepestAscent<TProblem, TState, TObserver>(ref TProblem problem, ref TState state, in RestartOptions options, ref Rng rng, ref TObserver observer)
        where TProblem : struct, IEnumerableNeighbourhood<TState>, IRandomisable<TState>
        where TState : struct
        where TObserver : struct, ISearchObserver<TState>
    {
        Run.RequireSeeded(rng);
        var start = Stopwatch.GetTimestamp();
        var ctx = new ClimbContext(options.Stop, options.RestartStop, true, options.Objective, Run.OrDefault(options.BatchSize, DefaultBatchSize), start);
        var restarts = Run.OrDefault(options.Restarts, DefaultRestarts);

        TState a = default, b = default, c = default;
        problem.Copy(in state, ref a);
        problem.Copy(in state, ref b);
        problem.Copy(in state, ref c);

        var completed = 0;
        var reason = StopReason.RestartsCompleted;
        while (completed < restarts)
        {
            ctx.BeginClimb();
            problem.Randomise(ref a, ref rng);
            var key = ctx.Sign * problem.Evaluate(in a);
            ctx.Evaluations++;

            StopReason climbReason;
            bool local;
            if (!ctx.Improved(key, in a, ref observer, out climbReason, out local))
            {
                climbReason = Climbs.SteepestAscent(ref problem, ref a, ref b, ref c, ref key, ref ctx, ref observer, out local);
            }

            completed++;
            if (ctx.ImprovedGlobal)
            {
                problem.Copy(in a, ref state);
            }

            if (!local)
            {
                reason = climbReason;
                break;
            }
        }

        return Finish(in ctx, reason, completed);
    }

    // ---------------------------------------------------------------- Helpers

    private static double Begin<TProblem, TState>(ref TProblem problem, in TState initial, ref ClimbContext ctx)
        where TProblem : struct, IProblem<TState>
        where TState : struct
    {
        var key = ctx.Sign * problem.Evaluate(in initial);
        ctx.Evaluations = 1;
        ctx.BestKey = key;
        ctx.BeginClimb();
        return key;
    }

    private static SearchResult Finish(in ClimbContext ctx, StopReason reason, int restarts) =>
        new(ctx.Sign * ctx.BestKey, ctx.Iterations, ctx.Evaluations, Run.Elapsed(ctx.Start), reason, restarts,
            ctx.Sign < 0 ? Objective.Maximise : Objective.Minimise);
}
