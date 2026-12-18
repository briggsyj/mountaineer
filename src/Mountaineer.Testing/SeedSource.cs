// Copyright (C) 2026 Mountaineer contributors
// SPDX-License-Identifier: LGPL-3.0-only

using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;

namespace Mountaineer.Testing;

/// <summary>Where a trial's per-run seeds come from.</summary>
public abstract class SeedSource
{
    private protected SeedSource()
    {
    }

    /// <summary>Seeds <c>start, start + 1, …</c>. The default, starting at 1.</summary>
    /// <param name="start">The first seed.</param>
    public static SeedSource Sequential(ulong start = 1) => new SequentialSeeds(start);

    /// <summary>An explicit list of seeds. The trial runs once per seed.</summary>
    /// <param name="seeds">The seeds. Must be distinct.</param>
    public static SeedSource Fixed(params ulong[] seeds) => new FixedSeeds(seeds);

    /// <summary>Fresh random seeds on every trial. Opt-in: failures print every seed so runs can be replayed.</summary>
    public static SeedSource Random() => new RandomSeeds();

    /// <summary>Gets whether seeds change between trials.</summary>
    public virtual bool IsRandom => false;

    /// <summary>Gets the number of seeds this source fixes, or <c>null</c> if it can produce any number.</summary>
    public virtual int? Count => null;

    /// <summary>A short machine-readable name: <c>sequential</c>, <c>fixed</c> or <c>random</c>.</summary>
    public abstract string Kind { get; }

    /// <summary>Produces the seeds for <paramref name="runs"/> runs.</summary>
    /// <param name="runs">Number of runs.</param>
    public abstract ulong[] Generate(int runs);

    internal abstract IReadOnlyDictionary<string, object> Describe();

    private sealed class SequentialSeeds : SeedSource
    {
        private readonly ulong _start;

        public SequentialSeeds(ulong start) => _start = start;

        public override string Kind => "sequential";

        public override ulong[] Generate(int runs) => Enumerable.Range(0, runs).Select(i => _start + (ulong)i).ToArray();

        internal override IReadOnlyDictionary<string, object> Describe() =>
            new SortedDictionary<string, object> { ["kind"] = Kind, ["start"] = _start };

        public override string ToString() => $"sequential from {_start}";
    }

    private sealed class FixedSeeds : SeedSource
    {
        private readonly ulong[] _seeds;

        public FixedSeeds(ulong[] seeds)
        {
            ArgumentNullException.ThrowIfNull(seeds);
            if (seeds.Length == 0)
            {
                throw new ArgumentException("At least one seed is needed.", nameof(seeds));
            }

            if (seeds.Distinct().Count() != seeds.Length)
            {
                throw new ArgumentException("Seeds must be distinct.", nameof(seeds));
            }

            _seeds = (ulong[])seeds.Clone();
        }

        public override int? Count => _seeds.Length;

        public override string Kind => "fixed";

        public override ulong[] Generate(int runs)
        {
            if (runs != _seeds.Length)
            {
                throw new InvalidOperationException($"The fixed seed list has {_seeds.Length} seeds but the trial asks for {runs} runs.");
            }

            return (ulong[])_seeds.Clone();
        }

        internal override IReadOnlyDictionary<string, object> Describe() =>
            new SortedDictionary<string, object> { ["kind"] = Kind, ["values"] = _seeds };

        public override string ToString() => $"fixed ({_seeds.Length} seeds)";
    }

    private sealed class RandomSeeds : SeedSource
    {
        public override bool IsRandom => true;

        public override string Kind => "random";

        public override ulong[] Generate(int runs)
        {
            var seeds = new HashSet<ulong>();
            Span<byte> buffer = stackalloc byte[8];
            while (seeds.Count < runs)
            {
                RandomNumberGenerator.Fill(buffer);
                seeds.Add(BitConverter.ToUInt64(buffer));
            }

            return seeds.ToArray();
        }

        internal override IReadOnlyDictionary<string, object> Describe() =>
            new SortedDictionary<string, object> { ["kind"] = Kind };

        public override string ToString() => "random";
    }
}
