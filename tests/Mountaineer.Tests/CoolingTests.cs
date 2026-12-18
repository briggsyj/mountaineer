// Copyright (C) 2026 Mountaineer contributors
// SPDX-License-Identifier: LGPL-3.0-only

using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;

namespace Mountaineer.Tests;

/// <summary>Spec: cooling schedules.</summary>
public class CoolingTests
{
    [Fact]
    public void Linear_cooling_subtracts_and_floors()
    {
        var c = new LinearCooling(initial: 10, decrement: 3, minimum: 2);
        Assert.Equal(10, c.InitialTemperature);
        Assert.Equal(7, c.Next(10, 0, 0.5));
        Assert.Equal(2, c.Next(4, 0, 0.5));
    }

    [Fact]
    public void Geometric_cooling_multiplies()
    {
        var c = new GeometricCooling(initial: 8, alpha: 0.5);
        Assert.Equal(4, c.Next(8, 0, 0.5));
        Assert.Throws<ArgumentOutOfRangeException>(() => new GeometricCooling(1, 1.5));
        Assert.Throws<ArgumentOutOfRangeException>(() => new GeometricCooling(0, 0.5));
    }

    [Fact]
    public void Logarithmic_cooling_falls_with_log_of_iterations()
    {
        var c = new LogarithmicCooling(initial: 10, rate: 1);
        Assert.Equal(10, c.Next(10, 0, 0.5));
        Assert.Equal(10 / (1 + Math.Log(1 + 99)), c.Next(10, 99, 0.5), 12);
        Assert.True(c.Next(0, 10_000, 0) < c.Next(0, 100, 0));
    }

    [Fact]
    public void Adaptive_cooling_moves_towards_the_target_rate()
    {
        var c = new AdaptiveCooling(initial: 1, targetAcceptance: 0.4);
        Assert.True(c.Next(1.0, 100, 0.9) < 1.0); // too many accepted: cool down
        var d = new AdaptiveCooling(initial: 1, targetAcceptance: 0.4);
        Assert.True(d.Next(1.0, 100, 0.1) > 1.0); // too few accepted: heat up
        var e = new AdaptiveCooling(initial: 1, targetAcceptance: 0.4);
        Assert.Equal(1.0, e.Next(1.0, 100, 0.4), 12);
    }

    [Fact]
    public void Adaptive_cooling_target_decays()
    {
        var c = new AdaptiveCooling(initial: 1, targetAcceptance: 0.5, targetDecay: 0.5);
        c.Next(1, 0, 0.5);
        Assert.Equal(0.25, c.CurrentTarget, 12);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(10)]
    [InlineData(1_000)]
    [InlineData(25_000)]
    public void Schedule_receives_the_batch_acceptance_rate_for_any_batch_size(int batchSize)
    {
        var rates = new List<double>();
        var problem = new AlwaysWorse();
        var state = 0L;
        const int Iterations = 100_000;
        SimulatedAnnealing.Run(ref problem, ref state, AnnealingOptions.Create(new RecordingCooling(1.0, rates)) with
        {
            Seed = 3,
            BatchSize = batchSize,
            Stop = Stop.After(iterations: Iterations),
        });

        Assert.Equal(Iterations / batchSize, rates.Count);
        Assert.All(rates, r => Assert.InRange(r, 0.0, 1.0));
        if (batchSize >= 1_000)
        {
            Assert.All(rates, r => Assert.Equal(Math.Exp(-1), r, tolerance: 0.07));
        }
        else
        {
            Assert.Equal(Math.Exp(-1), rates.Average(), tolerance: 0.01);
        }
    }

    [Fact]
    public void Adaptive_cooling_tracks_target_end_to_end()
    {
        var problem = new AlwaysWorse();
        var state = 0L;
        var tracker = new TemperatureTracker();
        var options = AnnealingOptions.Create(new AdaptiveCooling(initial: 10.0, targetAcceptance: 0.2)) with
        {
            Seed = 5,
            BatchSize = 500,
            Stop = Stop.After(iterations: 200_000),
        };

        SimulatedAnnealing.Run(ref problem, ref state, options, ref tracker);

        var lateRates = tracker.Rates.Skip(tracker.Rates.Count / 2).Average();
        Assert.Equal(0.2, lateRates, tolerance: 0.03);
    }

    private struct TemperatureTracker : ISearchObserver<long>
    {
        private List<double>? _rates;

        public List<double> Rates => _rates ??= new List<double>();

        public void OnImproved(in long best, double score, long iteration)
        {
        }

        public void OnBatch(in SearchProgress progress) => Rates.Add(progress.AcceptanceRate);
    }
}
