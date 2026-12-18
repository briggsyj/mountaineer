// Copyright (C) 2026 Mountaineer contributors
// SPDX-License-Identifier: LGPL-3.0-only

namespace Mountaineer;

/// <summary>Options for first-improvement, stochastic and steepest-ascent hill climbing.</summary>
/// <remarks>Numeric options left at 0 use their documented default, so <c>default(ClimbOptions)</c> is valid.</remarks>
public readonly record struct ClimbOptions
{
    /// <summary>Whether lower or higher scores are better. Defaults to <see cref="Objective.Minimise"/>.</summary>
    public Objective Objective { get; init; }

    /// <summary>Seed for the run's <see cref="Rng"/>. Ignored by overloads that take a <c>ref Rng</c>.</summary>
    public ulong Seed { get; init; }

    /// <summary>Stopping rules. Required for every variant except steepest ascent, which also stops at a local optimum.</summary>
    public Stop Stop { get; init; }

    /// <summary>Iterations between observer <c>OnBatch</c> calls. 0 means 1,000.</summary>
    public int BatchSize { get; init; }

    /// <summary>Neighbours sampled per iteration by stochastic hill climbing. 0 means 8.</summary>
    public int StochasticSamples { get; init; }
}

/// <summary>Options for random-restart hill climbing.</summary>
/// <remarks>Numeric options left at 0 use their documented default.</remarks>
public readonly record struct RestartOptions
{
    /// <summary>Whether lower or higher scores are better. Defaults to <see cref="Objective.Minimise"/>.</summary>
    public Objective Objective { get; init; }

    /// <summary>Seed for the run's <see cref="Rng"/>. Ignored by overloads that take a <c>ref Rng</c>.</summary>
    public ulong Seed { get; init; }

    /// <summary>Number of climbs from randomised starts. 0 means 10.</summary>
    public int Restarts { get; init; }

    /// <summary>Stopping rules for the whole run, across all restarts. Optional.</summary>
    public Stop Stop { get; init; }

    /// <summary>
    /// Stopping rules for each climb. Iteration and no-improvement limits count from the start of that climb.
    /// Required for first-improvement restarts; optional for steepest-ascent restarts, which also stop at a local optimum.
    /// </summary>
    public Stop RestartStop { get; init; }

    /// <summary>Iterations between observer <c>OnBatch</c> calls. 0 means 1,000.</summary>
    public int BatchSize { get; init; }
}

/// <summary>Options for simulated annealing.</summary>
/// <typeparam name="TCooling">The cooling schedule type.</typeparam>
/// <remarks>Create with <see cref="AnnealingOptions.Create{TCooling}"/> and adjust with <c>with</c>.</remarks>
public readonly record struct AnnealingOptions<TCooling>
    where TCooling : struct, ICoolingSchedule
{
    /// <summary>Creates options with the given cooling schedule and defaults for everything else.</summary>
    /// <param name="cooling">The cooling schedule.</param>
    public AnnealingOptions(TCooling cooling) => Cooling = cooling;

    /// <summary>The cooling schedule. Each run starts from a copy of it.</summary>
    public TCooling Cooling { get; init; }

    /// <summary>Whether lower or higher scores are better. Defaults to <see cref="Objective.Minimise"/>.</summary>
    public Objective Objective { get; init; }

    /// <summary>Seed for the run's <see cref="Rng"/>. Ignored by overloads that take a <c>ref Rng</c>.</summary>
    public ulong Seed { get; init; }

    /// <summary>Stopping rules. At least one is required.</summary>
    public Stop Stop { get; init; }

    /// <summary>Iterations per batch. The temperature is updated, and observers notified, once per batch. 0 means 100.</summary>
    public int BatchSize { get; init; }
}

/// <summary>Factory for <see cref="AnnealingOptions{TCooling}"/> that infers the cooling type.</summary>
public static class AnnealingOptions
{
    /// <summary>Creates annealing options with the given cooling schedule.</summary>
    /// <typeparam name="TCooling">The cooling schedule type, inferred.</typeparam>
    /// <param name="cooling">The cooling schedule.</param>
    public static AnnealingOptions<TCooling> Create<TCooling>(TCooling cooling)
        where TCooling : struct, ICoolingSchedule => new(cooling);
}
