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
    private static CoolingStep Step(double t, double t0 = 10, long iteration = 0, double rate = 0.5) => new(t, t0, iteration, rate);

    [Fact]
    public void Linear_cooling_subtracts_a_share_of_the_initial_temperature_and_floors()
    {
        var c = new LinearCooling(decrement: 0.3, minimum: 0.2);
        Assert.Equal(7, c.Next(Step(10)), 12);
        Assert.Equal(2, c.Next(Step(4)), 12);
        Assert.Throws<ArgumentOutOfRangeException>(() => new LinearCooling(0));
        Assert.Throws<ArgumentOutOfRangeException>(() => new LinearCooling(0.1, minimum: 1));
    }

    [Fact]
    public void Geometric_cooling_multiplies()
    {
        var c = new GeometricCooling(alpha: 0.5);
        Assert.Equal(4, c.Next(Step(8)));
        Assert.Throws<ArgumentOutOfRangeException>(() => new GeometricCooling(1.5));
        Assert.Throws<ArgumentOutOfRangeException>(() => new GeometricCooling(0));
    }

    [Fact]
    public void Geometric_cooling_over_a_budget_reaches_the_final_ratio_at_the_end()
    {
        var c = GeometricCooling.Over(iterations: 100_000, batchSize: 100, finalRatio: 1e-3);
        Assert.Equal(1e-3, Math.Pow(c.Alpha, 1_000), 9);
        Assert.Throws<ArgumentOutOfRangeException>(() => GeometricCooling.Over(0));
        Assert.Throws<ArgumentOutOfRangeException>(() => GeometricCooling.Over(10, finalRatio: 1));
    }

    [Fact]
    public void Logarithmic_cooling_falls_with_log_of_iterations()
    {
        var c = new LogarithmicCooling(rate: 1);
        Assert.Equal(10, c.Next(Step(10, iteration: 0)));
        Assert.Equal(10 / (1 + Math.Log(1 + 99)), c.Next(Step(10, iteration: 99)), 12);
        Assert.True(c.Next(Step(0, iteration: 10_000)) < c.Next(Step(0, iteration: 100)));
    }

    [Fact]
    public void Adaptive_cooling_moves_towards_the_target_rate()
    {
        var c = new AdaptiveCooling(targetAcceptance: 0.4);
        Assert.True(c.Next(Step(1.0, t0: 1, rate: 0.9)) < 1.0); // too many accepted: cool down
        var d = new AdaptiveCooling(targetAcceptance: 0.4);
        Assert.True(d.Next(Step(1.0, t0: 1, rate: 0.1)) > 1.0); // too few accepted: heat up
        var e = new AdaptiveCooling(targetAcceptance: 0.4);
        Assert.Equal(1.0, e.Next(Step(1.0, t0: 1, rate: 0.4)), 12);
    }

    [Fact]
    public void Adaptive_cooling_target_decays()
    {
        var c = new AdaptiveCooling(targetAcceptance: 0.5, targetDecay: 0.5);
        c.Next(Step(1, t0: 1));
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
        SimulatedAnnealing.Run(ref problem, ref state, new RecordingCooling(rates), new AnnealingOptions
        {
            InitialTemperature = 1.0,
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
        var cooling = new AdaptiveCooling(targetAcceptance: 0.2);
        var options = new AnnealingOptions
        {
            InitialTemperature = 10.0,
            Seed = 5,
            BatchSize = 500,
            Stop = Stop.After(iterations: 200_000),
        };

        SimulatedAnnealing.Run(ref problem, ref state, cooling, options, ref tracker);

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
