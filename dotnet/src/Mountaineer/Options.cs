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
/// <remarks>
/// <para>Numeric options left at 0 use their documented default, so <c>default(AnnealingOptions)</c> is valid apart from <see cref="Stop"/>.</para>
/// <para>
/// The cooling schedule is not an option: pass it to <see cref="SimulatedAnnealing"/> as an argument, or
/// leave it out to use <see cref="GeometricCooling.Over"/> the iteration budget. Keeping it out of the
/// options keeps this type non-generic, so <c>new AnnealingOptions { ... }</c> works without naming a
/// schedule type.
/// </para>
/// </remarks>
public readonly record struct AnnealingOptions
{
    /// <summary>The batch size used when <see cref="BatchSize"/> is 0.</summary>
    public const int DefaultBatchSize = 100;

    /// <summary>The initial acceptance rate used when <see cref="InitialAcceptance"/> is 0.</summary>
    public const double DefaultInitialAcceptance = 0.8;

    /// <summary>Whether lower or higher scores are better. Defaults to <see cref="Objective.Minimise"/>.</summary>
    public Objective Objective { get; init; }

    /// <summary>Seed for the run's <see cref="Rng"/>. Ignored by overloads that take a <c>ref Rng</c>.</summary>
    public ulong Seed { get; init; }

    /// <summary>Stopping rules. At least one rule that ends the run on its own is required.</summary>
    public Stop Stop { get; init; }

    /// <summary>Iterations per batch. The temperature is updated, and observers notified, once per batch. 0 means 100.</summary>
    public int BatchSize { get; init; }

    /// <summary>
    /// The starting temperature. 0 (the default) estimates it from the problem, so that a typical
    /// worsening move is accepted with probability <see cref="InitialAcceptance"/> at the start.
    /// </summary>
    /// <remarks>
    /// The estimate samples <see cref="BatchSize"/> neighbours of the starting state before the run
    /// begins, using the run's <see cref="Rng"/>, so it is repeatable. Those evaluations are counted in
    /// <see cref="SearchResult.Evaluations"/> but not in <see cref="SearchResult.Iterations"/>.
    /// </remarks>
    public double InitialTemperature { get; init; }

    /// <summary>
    /// The share of worsening moves to accept at the start when the initial temperature is estimated,
    /// in (0, 1). 0 means 0.8. Ignored when <see cref="InitialTemperature"/> is set.
    /// </summary>
    public double InitialAcceptance { get; init; }
}
