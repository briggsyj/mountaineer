// Copyright (C) 2026 Mountaineer contributors
// SPDX-License-Identifier: LGPL-3.0-only

using System;

namespace Mountaineer;

/// <summary>
/// A simulated-annealing cooling schedule: how the temperature changes from batch to batch.
/// Implement on a <c>struct</c>; it may hold mutable state, because each run works on its own copy.
/// </summary>
/// <remarks>
/// A schedule describes the shape of the cooling, not its scale. The starting temperature comes from
/// <see cref="AnnealingOptions.InitialTemperature"/>, or is estimated from the problem when that is
/// left at 0, and is passed to every call in <see cref="CoolingStep.InitialTemperature"/>. Keeping the
/// scale out of the schedule means one schedule works for problems whose scores differ by orders of
/// magnitude.
/// </remarks>
public interface ICoolingSchedule
{
    /// <summary>Returns the temperature for the next batch. Called once per batch of iterations.</summary>
    /// <param name="step">The state of the run at the end of the batch just finished.</param>
    /// <returns>The next temperature. Must be non-negative; 0 makes annealing a greedy climb.</returns>
    double Next(in CoolingStep step);
}

/// <summary>What a cooling schedule sees at the end of each batch.</summary>
/// <param name="Temperature">The temperature used for the batch just finished.</param>
/// <param name="InitialTemperature">The temperature the run started at.</param>
/// <param name="Iteration">Total iterations run so far.</param>
/// <param name="AcceptanceRate">The share of moves accepted in the batch just finished, from 0 to 1.</param>
/// <remarks>
/// A parameter object rather than separate arguments, so information can be added later without
/// breaking user schedules.
/// </remarks>
public readonly record struct CoolingStep(double Temperature, double InitialTemperature, long Iteration, double AcceptanceRate);

/// <summary>
/// Lowers the temperature by a fixed share of the initial temperature each batch, down to a floor.
/// </summary>
public struct LinearCooling : ICoolingSchedule
{
    /// <summary>Creates a linear schedule.</summary>
    /// <param name="decrement">Share of the initial temperature subtracted per batch, in (0, 1].</param>
    /// <param name="minimum">Lowest temperature, as a share of the initial temperature, in [0, 1).</param>
    public LinearCooling(double decrement, double minimum = 0.0)
    {
        if (!(decrement > 0.0 && decrement <= 1.0))
        {
            throw new ArgumentOutOfRangeException(nameof(decrement), decrement, "Must be in (0, 1].");
        }

        if (!(minimum >= 0.0 && minimum < 1.0))
        {
            throw new ArgumentOutOfRangeException(nameof(minimum), minimum, "Must be in [0, 1).");
        }

        Decrement = decrement;
        Minimum = minimum;
    }

    /// <summary>Share of the initial temperature subtracted per batch.</summary>
    public double Decrement { get; }

    /// <summary>Lowest temperature, as a share of the initial temperature.</summary>
    public double Minimum { get; }

    /// <inheritdoc />
    public readonly double Next(in CoolingStep step)
    {
        Guard.Constructed(Decrement > 0.0, nameof(LinearCooling));
        return Math.Max(Minimum * step.InitialTemperature, step.Temperature - (Decrement * step.InitialTemperature));
    }
}

/// <summary>Multiplies the temperature by a constant factor each batch.</summary>
public struct GeometricCooling : ICoolingSchedule
{
    /// <summary>Creates a geometric schedule.</summary>
    /// <param name="alpha">Factor applied per batch, in (0, 1]. Typical values are 0.95 to 0.9999.</param>
    public GeometricCooling(double alpha)
    {
        if (!(alpha > 0.0 && alpha <= 1.0))
        {
            throw new ArgumentOutOfRangeException(nameof(alpha), alpha, "Alpha must be in (0, 1].");
        }

        Alpha = alpha;
    }

    /// <summary>Factor applied per batch.</summary>
    public double Alpha { get; }

    /// <summary>
    /// Creates a schedule that cools from the initial temperature to <paramref name="finalRatio"/> of it
    /// over <paramref name="iterations"/> iterations.
    /// </summary>
    /// <param name="iterations">The run's iteration budget. Must be positive.</param>
    /// <param name="batchSize">Iterations per batch, as set in the options. Must be positive.</param>
    /// <param name="finalRatio">Final temperature as a share of the initial one, in (0, 1). Defaults to 0.001.</param>
    /// <remarks>
    /// This is the schedule <see cref="SimulatedAnnealing"/> uses when none is given and the stopping
    /// rules include an iteration limit, so the search spends its whole budget cooling rather than
    /// freezing early or ending hot.
    /// </remarks>
    public static GeometricCooling Over(long iterations, int batchSize = AnnealingOptions.DefaultBatchSize, double finalRatio = 1e-3)
    {
        if (iterations <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(iterations), iterations, "Must be positive.");
        }

        if (batchSize <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(batchSize), batchSize, "Must be positive.");
        }

        if (!(finalRatio > 0.0 && finalRatio < 1.0))
        {
            throw new ArgumentOutOfRangeException(nameof(finalRatio), finalRatio, "Must be in (0, 1).");
        }

        var batches = Math.Max(1.0, (double)iterations / batchSize);
        return new GeometricCooling(Math.Pow(finalRatio, 1.0 / batches));
    }

    /// <inheritdoc />
    public readonly double Next(in CoolingStep step)
    {
        Guard.Constructed(Alpha > 0.0, nameof(GeometricCooling));
        return step.Temperature * Alpha;
    }
}

/// <summary>
/// Logarithmic cooling: <c>T = initial / (1 + rate × ln(1 + iteration))</c>. Cools slowly, which suits
/// rugged landscapes.
/// </summary>
public struct LogarithmicCooling : ICoolingSchedule
{
    /// <summary>Creates a logarithmic schedule.</summary>
    /// <param name="rate">How quickly the temperature falls. Must be positive.</param>
    public LogarithmicCooling(double rate)
    {
        Guard.Positive(rate, nameof(rate));
        Rate = rate;
    }

    /// <summary>How quickly the temperature falls.</summary>
    public double Rate { get; }

    /// <inheritdoc />
    public readonly double Next(in CoolingStep step)
    {
        Guard.Constructed(Rate > 0.0, nameof(LogarithmicCooling));
        return step.InitialTemperature / (1.0 + (Rate * Math.Log(1.0 + step.Iteration)));
    }
}

/// <summary>
/// Adaptive cooling: after each batch, moves the temperature towards the value that gives a target
/// acceptance rate. <c>T ← T × exp(gain × (target − acceptanceRate))</c>, so the temperature falls when
/// too many moves are accepted and rises when too few are. The target can decay each batch, so the
/// search still settles.
/// </summary>
public struct AdaptiveCooling : ICoolingSchedule
{
    private double _target;

    /// <summary>Creates an adaptive schedule with the default parameters.</summary>
    /// <remarks>
    /// Declared explicitly because <c>new AdaptiveCooling()</c> would otherwise bind to the
    /// all-zero struct default instead of the constructor below with its optional parameters.
    /// </remarks>
    public AdaptiveCooling()
        : this(targetAcceptance: 0.44)
    {
    }

    /// <summary>Creates an adaptive schedule.</summary>
    /// <param name="targetAcceptance">Acceptance rate to aim for, in (0, 1).</param>
    /// <param name="gain">How strongly the temperature reacts. Must be positive.</param>
    /// <param name="targetDecay">Factor applied to the target after each batch, in (0, 1]. 1 keeps it fixed.</param>
    /// <param name="minimum">Lowest temperature, as a share of the initial temperature, in (0, 1]. Defaults to 1e-12.</param>
    /// <param name="maximum">Highest temperature, as a multiple of the initial temperature, at least 1. Defaults to 1e6.</param>
    public AdaptiveCooling(double targetAcceptance = 0.44, double gain = 1.0, double targetDecay = 1.0, double minimum = 1e-12, double maximum = 1e6)
    {
        if (!(targetAcceptance > 0.0 && targetAcceptance < 1.0))
        {
            throw new ArgumentOutOfRangeException(nameof(targetAcceptance), targetAcceptance, "Must be in (0, 1).");
        }

        Guard.Positive(gain, nameof(gain));
        if (!(targetDecay > 0.0 && targetDecay <= 1.0))
        {
            throw new ArgumentOutOfRangeException(nameof(targetDecay), targetDecay, "Must be in (0, 1].");
        }

        if (!(minimum > 0.0 && minimum <= 1.0))
        {
            throw new ArgumentOutOfRangeException(nameof(minimum), minimum, "Must be in (0, 1].");
        }

        if (!(maximum >= 1.0) || double.IsInfinity(maximum))
        {
            throw new ArgumentOutOfRangeException(nameof(maximum), maximum, "Must be finite and at least 1.");
        }

        TargetAcceptance = targetAcceptance;
        Gain = gain;
        TargetDecay = targetDecay;
        Minimum = minimum;
        Maximum = maximum;
        _target = targetAcceptance;
    }

    /// <summary>The starting acceptance-rate target.</summary>
    public double TargetAcceptance { get; }

    /// <summary>How strongly the temperature reacts to the gap between target and observed rate.</summary>
    public double Gain { get; }

    /// <summary>Factor applied to the target after each batch.</summary>
    public double TargetDecay { get; }

    /// <summary>Lowest temperature, as a share of the initial temperature.</summary>
    public double Minimum { get; }

    /// <summary>Highest temperature, as a multiple of the initial temperature.</summary>
    public double Maximum { get; }

    /// <summary>The acceptance-rate target for the next batch.</summary>
    public readonly double CurrentTarget => _target;

    /// <inheritdoc />
    public double Next(in CoolingStep step)
    {
        Guard.Constructed(Gain > 0.0, nameof(AdaptiveCooling));
        var next = step.Temperature * Math.Exp(Gain * (_target - step.AcceptanceRate));
        _target *= TargetDecay;
        return Math.Clamp(next, Minimum * step.InitialTemperature, Maximum * step.InitialTemperature);
    }
}

internal static class Guard
{
    /*
     * A default-constructed schedule (default(GeometricCooling), or a field never assigned) has every
     * parameter at 0, which would quietly freeze the search into a greedy climb after one batch. The
     * check runs once per batch, so it costs nothing measurable.
     */
    public static void Constructed(bool constructed, string type)
    {
        if (!constructed)
        {
            Throw(type);
        }

        static void Throw(string type) => throw new InvalidOperationException(
            $"{type} was default-constructed. Create it with its constructor, or leave the schedule out to use the default.");
    }

    public static void Positive(double value, string name)
    {
        if (!(value > 0.0) || double.IsInfinity(value))
        {
            throw new ArgumentOutOfRangeException(name, value, "Must be a positive, finite number.");
        }
    }

    public static void NonNegative(double value, string name)
    {
        if (!(value >= 0.0) || double.IsInfinity(value))
        {
            throw new ArgumentOutOfRangeException(name, value, "Must be a non-negative, finite number.");
        }
    }
}
