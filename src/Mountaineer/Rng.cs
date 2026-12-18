// Copyright (C) 2026 Mountaineer contributors
// SPDX-License-Identifier: LGPL-3.0-only

using System;
using System.Runtime.CompilerServices;

namespace Mountaineer;

/// <summary>
/// A seedable, allocation-free pseudo-random number generator (xoshiro256**).
/// </summary>
/// <remarks>
/// <para>
/// <see cref="Rng"/> is a mutable struct: always pass it by <c>ref</c>, never by value, or the
/// copy's stream will diverge from the original. Its output for a given seed is fixed and does
/// not change between .NET versions, unlike <see cref="Random"/>.
/// </para>
/// <para><c>default(Rng)</c> is not a valid generator. Create one with <see cref="Rng(ulong)"/>.</para>
/// </remarks>
public struct Rng
{
    private ulong _s0;
    private ulong _s1;
    private ulong _s2;
    private ulong _s3;

    /// <summary>Creates a generator whose stream is fully determined by <paramref name="seed"/>.</summary>
    /// <param name="seed">Any value, including 0.</param>
    public Rng(ulong seed)
    {
        // Expand the seed with SplitMix64, as recommended by the xoshiro authors.
        var x = seed;
        _s0 = SplitMix64(ref x);
        _s1 = SplitMix64(ref x);
        _s2 = SplitMix64(ref x);
        _s3 = SplitMix64(ref x);
    }

    /// <summary>Gets whether this generator was seeded. <c>default(Rng)</c> is not.</summary>
    public readonly bool IsInitialised => (_s0 | _s1 | _s2 | _s3) != 0;

    /// <summary>Returns the next 64 random bits.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public ulong NextUInt64()
    {
        var result = RotateLeft(_s1 * 5, 7) * 9;
        var t = _s1 << 17;
        _s2 ^= _s0;
        _s3 ^= _s1;
        _s1 ^= _s2;
        _s0 ^= _s3;
        _s2 ^= t;
        _s3 = RotateLeft(_s3, 45);
        return result;
    }

    /// <summary>Returns a uniformly distributed double in [0, 1).</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public double NextDouble() => (NextUInt64() >> 11) * (1.0 / (1UL << 53));

    /// <summary>Returns a uniformly distributed integer in [0, <paramref name="max"/>).</summary>
    /// <param name="max">Exclusive upper bound. Must be greater than 0.</param>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public int NextInt(int max)
    {
        if (max <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(max), max, "The upper bound must be positive.");
        }

        return (int)NextUIntBelow((ulong)max);
    }

    /// <summary>Returns a uniformly distributed integer in [<paramref name="min"/>, <paramref name="max"/>).</summary>
    /// <param name="min">Inclusive lower bound.</param>
    /// <param name="max">Exclusive upper bound. Must be greater than <paramref name="min"/>.</param>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public int NextInt(int min, int max)
    {
        if (max <= min)
        {
            ThrowMaxNotAboveMin();
        }

        return (int)(min + (long)NextUIntBelow((ulong)((long)max - min)));
    }

    // Lemire's nearly divisionless method: unbiased, rarely loops. range must be in [1, 2^32].
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private ulong NextUIntBelow(ulong range)
    {
        var m = (NextUInt64() >> 32) * range;
        var low = m & 0xFFFF_FFFFUL;
        if (low < range)
        {
            var threshold = (0x1_0000_0000UL - range) % range;
            while (low < threshold)
            {
                m = (NextUInt64() >> 32) * range;
                low = m & 0xFFFF_FFFFUL;
            }
        }

        return m >> 32;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static ulong RotateLeft(ulong x, int k) => (x << k) | (x >> (64 - k));

    private static ulong SplitMix64(ref ulong x)
    {
        var z = x += 0x9E3779B97F4A7C15UL;
        z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
        z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
        return z ^ (z >> 31);
    }

    private static void ThrowMaxNotAboveMin() =>
        throw new ArgumentOutOfRangeException("max", "The upper bound must be greater than the lower bound.");
}
