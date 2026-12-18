// Copyright (C) 2026 Mountaineer contributors
// SPDX-License-Identifier: LGPL-3.0-only

using System;
using System.Collections.Generic;
using System.IO;
using Xunit;

namespace Mountaineer.Testing.Tests;

/// <summary>Builds synthetic run results so statistics can be tested exactly.</summary>
internal static class Fake
{
    /// <summary>A run whose score is a pure function of its seed. Evaluations default to 1,000 + seed % 2, so runs differ.</summary>
    public static Func<TrialContext, SearchResult> Scores(Func<ulong, double> score, Func<ulong, long>? evaluations = null, Objective objective = Objective.Minimise) =>
        ctx => new SearchResult(score(ctx.Seed), 100, evaluations?.Invoke(ctx.Seed) ?? 1_000 + (long)(ctx.Seed % 2), TimeSpan.Zero, StopReason.MaxIterations, 0, objective);

    /// <summary>Runs 1..100 where exactly the seeds in <paramref name="failing"/> miss target 0.</summary>
    public static TrialBuilder WithFailures(int runs, ISet<ulong> failing) =>
        Trial.Of(Scores(seed => failing.Contains(seed) ? 1.0 : 0.0)).Runs(runs).TargetScore(0.0);
}

/// <summary>A tiny real problem: minimise |x − 50| on the integers.</summary>
public struct Distance : IProblem<int>
{
    public readonly double Evaluate(in int state) => Math.Abs(state - 50);

    public readonly void Neighbour(in int current, ref int candidate, ref Rng rng) => candidate = current + rng.NextInt(-3, 4);

    public readonly void Copy(in int source, ref int destination) => destination = source;
}

/// <summary>Tests that touch environment variables or the file system run alone, in a temp folder.</summary>
[CollectionDefinition("Environment", DisableParallelization = true)]
public sealed class EnvironmentCollection
{
}

/// <summary>Sets environment variables for one test and restores them after.</summary>
public sealed class EnvScope : IDisposable
{
    private static readonly string[] Names =
    {
        Baselines.UpdateVariable, Baselines.FolderVariable, Baselines.ArtifactVariable, Baselines.ReportVariable, Baselines.GitHubSummaryVariable,
    };

    private readonly Dictionary<string, string?> _saved = new();

    public EnvScope()
    {
        Folder = Path.Combine(Path.GetTempPath(), "mountaineer-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Folder);
        foreach (var name in Names)
        {
            _saved[name] = Environment.GetEnvironmentVariable(name);
            Environment.SetEnvironmentVariable(name, null);
        }

        Environment.SetEnvironmentVariable(Baselines.FolderVariable, Path.Combine(Folder, "baselines"));
    }

    public string Folder { get; }

    public string BaselinePath(string name) => Path.Combine(Folder, "baselines", name + ".baseline.json");

    public void Set(string name, string? value) => Environment.SetEnvironmentVariable(name, value);

    public void Dispose()
    {
        foreach (var (name, value) in _saved)
        {
            Environment.SetEnvironmentVariable(name, value);
        }

        try
        {
            Directory.Delete(Folder, recursive: true);
        }
        catch (IOException)
        {
        }
    }
}
