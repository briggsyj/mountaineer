// Copyright (C) 2026 Mountaineer contributors
// SPDX-License-Identifier: LGPL-3.0-only

using System;
using System.Collections.Generic;

namespace Mountaineer.Testing;

/// <summary>The statistics behind the assertions. Public so users can check the numbers.</summary>
public static class Statistics
{
    /// <summary>Seed used for every bootstrap, so confidence intervals are repeatable.</summary>
    public const ulong BootstrapSeed = 0x5EED_B007_57A9_0001;

    /// <summary>Number of bootstrap resamples.</summary>
    public const int BootstrapResamples = 1_000;

    /// <summary>The two-sided critical value z for a confidence level, such as 1.96 for 0.95.</summary>
    /// <param name="confidence">Confidence level in (0, 1).</param>
    public static double CriticalValue(double confidence)
    {
        RequireConfidence(confidence);
        return NormalQuantile(0.5 + (confidence / 2.0));
    }

    /// <summary>The Wilson score interval for <paramref name="successes"/> out of <paramref name="trials"/>.</summary>
    /// <param name="successes">Number of successes.</param>
    /// <param name="trials">Number of trials.</param>
    /// <param name="confidence">Two-sided confidence level.</param>
    public static (double Lower, double Upper) WilsonInterval(int successes, int trials, double confidence = 0.95)
    {
        if (trials <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(trials));
        }

        if (successes < 0 || successes > trials)
        {
            throw new ArgumentOutOfRangeException(nameof(successes));
        }

        var z = CriticalValue(confidence);
        var n = (double)trials;
        var p = successes / n;
        var z2 = z * z;
        var denominator = 1.0 + (z2 / n);
        var centre = (p + (z2 / (2.0 * n))) / denominator;
        var margin = z * Math.Sqrt((p * (1.0 - p) / n) + (z2 / (4.0 * n * n))) / denominator;
        return (Math.Max(0.0, centre - margin), Math.Min(1.0, centre + margin));
    }

    /// <summary>
    /// The fewest runs, all successful, whose Wilson lower bound reaches <paramref name="rate"/>, or
    /// <c>null</c> if no number of runs can (rate 1).
    /// </summary>
    /// <param name="rate">The success rate to prove.</param>
    /// <param name="confidence">Two-sided confidence level.</param>
    public static int? RunsNeededToProve(double rate, double confidence = 0.95)
    {
        if (rate <= 0.0)
        {
            return 1;
        }

        if (rate >= 1.0)
        {
            return null;
        }

        // With zero failures the Wilson lower bound is n / (n + z²).
        var z = CriticalValue(confidence);
        var n = (int)Math.Ceiling(rate * z * z / (1.0 - rate) - 1e-9);
        while (WilsonInterval(n, n, confidence).Lower < rate)
        {
            n++;
        }

        return Math.Max(1, n);
    }

    /// <summary>Linear-interpolation percentile (type 7) of sorted values. Infinite values are allowed.</summary>
    /// <param name="sorted">Values in ascending order.</param>
    /// <param name="percentile">Percentile from 0 to 100.</param>
    public static double Percentile(IReadOnlyList<double> sorted, double percentile)
    {
        if (sorted.Count == 0)
        {
            return double.NaN;
        }

        if (percentile < 0 || percentile > 100)
        {
            throw new ArgumentOutOfRangeException(nameof(percentile), "Percentile must be between 0 and 100.");
        }

        var position = (sorted.Count - 1) * percentile / 100.0;
        var lowIndex = (int)Math.Floor(position);
        var highIndex = Math.Min(lowIndex + 1, sorted.Count - 1);
        var fraction = position - lowIndex;
        var low = sorted[lowIndex];
        var high = sorted[highIndex];
        if (fraction == 0.0 || low == high)
        {
            return low;
        }

        if (double.IsInfinity(low) || double.IsInfinity(high))
        {
            return double.IsPositiveInfinity(high) ? high : low;
        }

        return low + ((high - low) * fraction);
    }

    /// <summary>
    /// A percentile bootstrap confidence interval for any statistic of <paramref name="items"/>,
    /// using <see cref="BootstrapResamples"/> resamples seeded with <see cref="BootstrapSeed"/>.
    /// </summary>
    /// <typeparam name="T">Item type.</typeparam>
    /// <param name="items">The sample.</param>
    /// <param name="statistic">Computes the statistic from a resample.</param>
    /// <param name="confidence">Two-sided confidence level.</param>
    public static (double Lower, double Upper) BootstrapInterval<T>(IReadOnlyList<T> items, Func<IReadOnlyList<T>, double> statistic, double confidence = 0.95)
    {
        RequireConfidence(confidence);
        if (items.Count == 0)
        {
            return (double.NaN, double.NaN);
        }

        var rng = new Rng(BootstrapSeed);
        var values = new double[BootstrapResamples];
        var resample = new T[items.Count];
        for (var b = 0; b < BootstrapResamples; b++)
        {
            for (var i = 0; i < resample.Length; i++)
            {
                resample[i] = items[rng.NextInt(items.Count)];
            }

            values[b] = statistic(resample);
        }

        Array.Sort(values);
        var tail = (1.0 - confidence) / 2.0 * 100.0;
        return (Percentile(values, tail), Percentile(values, 100.0 - tail));
    }

    /// <summary>Inverse of the standard normal CDF (Acklam's algorithm, relative error below 1.2e-9).</summary>
    /// <param name="p">Probability in (0, 1).</param>
    public static double NormalQuantile(double p)
    {
        if (!(p > 0.0 && p < 1.0))
        {
            throw new ArgumentOutOfRangeException(nameof(p));
        }

        double[] a = { -3.969683028665376e+01, 2.209460984245205e+02, -2.759285104469687e+02, 1.383577518672690e+02, -3.066479806614716e+01, 2.506628277459239e+00 };
        double[] b = { -5.447609879822406e+01, 1.615858368580409e+02, -1.556989798598866e+02, 6.680131188771972e+01, -1.328068155288572e+01 };
        double[] c = { -7.784894002430293e-03, -3.223964580411365e-01, -2.400758277161838e+00, -2.549732539343734e+00, 4.374664141464968e+00, 2.938163982698783e+00 };
        double[] d = { 7.784695709041462e-03, 3.224671290700398e-01, 2.445134137142996e+00, 3.754408661907416e+00 };
        const double Low = 0.02425;

        double q, r;
        if (p < Low)
        {
            q = Math.Sqrt(-2 * Math.Log(p));
            return (((((c[0] * q + c[1]) * q + c[2]) * q + c[3]) * q + c[4]) * q + c[5]) / ((((d[0] * q + d[1]) * q + d[2]) * q + d[3]) * q + 1);
        }

        if (p > 1 - Low)
        {
            q = Math.Sqrt(-2 * Math.Log(1 - p));
            return -(((((c[0] * q + c[1]) * q + c[2]) * q + c[3]) * q + c[4]) * q + c[5]) / ((((d[0] * q + d[1]) * q + d[2]) * q + d[3]) * q + 1);
        }

        q = p - 0.5;
        r = q * q;
        return (((((a[0] * r + a[1]) * r + a[2]) * r + a[3]) * r + a[4]) * r + a[5]) * q / (((((b[0] * r + b[1]) * r + b[2]) * r + b[3]) * r + b[4]) * r + 1);
    }

    internal static void RequireConfidence(double confidence)
    {
        if (!(confidence > 0.0 && confidence < 1.0))
        {
            throw new ArgumentOutOfRangeException(nameof(confidence), confidence, "Confidence must be in (0, 1), for example 0.95.");
        }
    }
}
