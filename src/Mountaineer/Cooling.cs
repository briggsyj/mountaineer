// Copyright (C) 2026 Mountaineer contributors
// SPDX-License-Identifier: LGPL-3.0-only

using System;

namespace Mountaineer;

/// <summary>
/// A simulated-annealing cooling schedule. Implement on a <c>struct</c>; it may hold mutable state,
/// because each run works on its own copy.
/// </summary>
public interface ICoolingSchedule
{
    /// <summary>The temperature at the start of a run.</summary>
    double InitialTemperature { get; }

    /// <summary>Returns the temperature for the next batch. Called once per batch of iterations.</summary>
    /// <param name="temperature">The temperature used for the batch just finished.</param>
    /// <param name="iteration">Total iterations run so far.</param>
    /// <param name="acceptanceRate">The share of moves accepted in the batch just finished, from 0 to 1.</param>
    double Next(double temperature, long iteration, double acceptanceRate);
}

/// <summary>Lowers the temperature by a fixed amount each batch, down to a floor.</summary>
public struct LinearCooling : ICoolingSchedule
{
    /// <summary>Creates a linear schedule.</summary>
    /// <param name="initial">Starting temperature. Must be positive.</param>
    /// <param name="decrement">Amount subtracted per batch. Must be non-negative.</param>
    /// <param name="minimum">Lowest temperature. Must be non-negative.</param>
    public LinearCooling(double initial, double decrement, double minimum = 0.0)
    {
        Guard.Positive(initial, nameof(initial));
        Guard.NonNegative(decrement, nameof(decrement));
        Guard.NonNegative(minimum, nameof(minimum));
        InitialTemperature = initial;
        Decrement = decrement;
        Minimum = minimum;
    }

    /// <inheritdoc />
    public double InitialTemperature { get; }

    /// <summary>Amount subtracted per batch.</summary>
    public double Decrement { get; }

    /// <summary>Lowest temperature.</summary>
    public double Minimum { get; }

    /// <inheritdoc />
    public readonly double Next(double temperature, long iteration, double acceptanceRate) =>
        Math.Max(Minimum, temperature - Decrement);
}

/// <summary>Multiplies the temperature by a constant factor each batch.</summary>
public struct GeometricCooling : ICoolingSchedule
{
    /// <summary>Creates a geometric schedule.</summary>
    /// <param name="initial">Starting temperature. Must be positive.</param>
    /// <param name="alpha">Factor applied per batch, in (0, 1].</param>
    public GeometricCooling(double initial, double alpha)
    {
        Guard.Positive(initial, nameof(initial));
        if (!(alpha > 0.0 && alpha <= 1.0))
        {
            throw new ArgumentOutOfRangeException(nameof(alpha), alpha, "Alpha must be in (0, 1].");
        }

        InitialTemperature = initial;
        Alpha = alpha;
    }

    /// <inheritdoc />
    public double InitialTemperature { get; }

    /// <summary>Factor applied per batch.</summary>
    public double Alpha { get; }

    /// <inheritdoc />
    public readonly double Next(double temperature, long iteration, double acceptanceRate) => temperature * Alpha;
}

/// <summary>
/// Logarithmic cooling: <c>T = initial / (1 + rate × ln(1 + iteration))</c>. Cools slowly, which suits
/// rugged landscapes.
/// </summary>
public struct LogarithmicCooling : ICoolingSchedule
{
    /// <summary>Creates a logarithmic schedule.</summary>
    /// <param name="initial">Starting temperature. Must be positive.</param>
    /// <param name="rate">How quickly the temperature falls. Must be positive.</param>
    public LogarithmicCooling(double initial, double rate = 1.0)
    {
        Guard.Positive(initial, nameof(initial));
        Guard.Positive(rate, nameof(rate));
        InitialTemperature = initial;
        Rate = rate;
    }

    /// <inheritdoc />
    public double InitialTemperature { get; }

    /// <summary>How quickly the temperature falls.</summary>
    public double Rate { get; }

    /// <inheritdoc />
    public readonly double Next(double temperature, long iteration, double acceptanceRate) =>
        InitialTemperature / (1.0 + (Rate * Math.Log(1.0 + iteration)));
}

/// <summary>
/// Adaptive cooling: after each batch, moves the temperature towards the value that gives a target
/// acceptance rate. <c>T ← T × exp(gain × (target − acceptanceRate))</c>, so the temperature falls when
/// too many moves are accepted and rises when too few are. The target can decay each batch, so the
/// search still settles. The temperature is clamped to [<see cref="MinimumTemperature"/>,
/// <see cref="MaximumTemperature"/>], so a long run of rejections cannot push it to infinity.
/// </summary>
public struct AdaptiveCooling : ICoolingSchedule
{
    private double _target;

    /// <summary>Creates an adaptive schedule.</summary>
    /// <param name="initial">Starting temperature. Must be positive.</param>
    /// <param name="targetAcceptance">Acceptance rate to aim for, in (0, 1).</param>
    /// <param name="gain">How strongly the temperature reacts. Must be positive.</param>
    /// <param name="targetDecay">Factor applied to the target after each batch, in (0, 1]. 1 keeps it fixed.</param>
    /// <param name="minimum">Lowest temperature. Must be positive and at most <paramref name="initial"/>. Defaults to <paramref name="initial"/> × 1e-12.</param>
    /// <param name="maximum">Highest temperature. Must be at least <paramref name="initial"/>. Defaults to <paramref name="initial"/> × 1e6.</param>
    public AdaptiveCooling(double initial, double targetAcceptance = 0.44, double gain = 1.0, double targetDecay = 1.0, double? minimum = null, double? maximum = null)
    {
        Guard.Positive(initial, nameof(initial));
        if (!(targetAcceptance > 0.0 && targetAcceptance < 1.0))
        {
            throw new ArgumentOutOfRangeException(nameof(targetAcceptance), targetAcceptance, "Must be in (0, 1).");
        }

        Guard.Positive(gain, nameof(gain));
        if (!(targetDecay > 0.0 && targetDecay <= 1.0))
        {
            throw new ArgumentOutOfRangeException(nameof(targetDecay), targetDecay, "Must be in (0, 1].");
        }

        var min = minimum ?? initial * 1e-12;
        var max = maximum ?? initial * 1e6;
        Guard.Positive(min, nameof(minimum));
        Guard.Positive(max, nameof(maximum));
        if (min > initial || max < initial)
        {
            throw new ArgumentOutOfRangeException(nameof(initial), initial, "The initial temperature must lie between the minimum and maximum.");
        }

        InitialTemperature = initial;
        TargetAcceptance = targetAcceptance;
        Gain = gain;
        TargetDecay = targetDecay;
        MinimumTemperature = min;
        MaximumTemperature = max;
        _target = targetAcceptance;
    }

    /// <inheritdoc />
    public double InitialTemperature { get; }

    /// <summary>The starting acceptance-rate target.</summary>
    public double TargetAcceptance { get; }

    /// <summary>How strongly the temperature reacts to the gap between target and observed rate.</summary>
    public double Gain { get; }

    /// <summary>Factor applied to the target after each batch.</summary>
    public double TargetDecay { get; }

    /// <summary>Lowest temperature the schedule will return.</summary>
    public double MinimumTemperature { get; }

    /// <summary>Highest temperature the schedule will return.</summary>
    public double MaximumTemperature { get; }

    /// <summary>The acceptance-rate target for the next batch.</summary>
    public readonly double CurrentTarget => _target;

    /// <inheritdoc />
    public double Next(double temperature, long iteration, double acceptanceRate)
    {
        var next = temperature * Math.Exp(Gain * (_target - acceptanceRate));
        _target *= TargetDecay;
        return Math.Clamp(next, MinimumTemperature, MaximumTemperature);
    }
}

internal static class Guard
{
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
