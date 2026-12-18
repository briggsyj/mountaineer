// Copyright (C) 2026 Mountaineer contributors
// SPDX-License-Identifier: LGPL-3.0-only

using System;
using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace Mountaineer.Testing;

/// <summary>The JSON baseline file, <c>baselines/&lt;name&gt;.baseline.json</c>.</summary>
public sealed class BaselineFile
{
    /// <summary>The current schema version.</summary>
    public const int CurrentSchemaVersion = 1;

    /// <summary>File format version.</summary>
    [JsonPropertyName("schemaVersion")]
    public int SchemaVersion { get; set; } = CurrentSchemaVersion;

    /// <summary>Baseline name.</summary>
    [JsonPropertyName("name")]
    public string Name { get; set; } = "";

    /// <summary>When the baseline was recorded.</summary>
    [JsonPropertyName("createdUtc")]
    public DateTimeOffset CreatedUtc { get; set; }

    /// <summary>Where it was recorded. Context only, except that time-based metrics are skipped when it differs.</summary>
    [JsonPropertyName("environment")]
    public BaselineEnvironment Environment { get; set; } = new();

    /// <summary>The trial settings behind the numbers.</summary>
    [JsonPropertyName("trial")]
    public BaselineTrial Trial { get; set; } = new();

    /// <summary>Tracked metrics by name.</summary>
    [JsonPropertyName("metrics")]
    public SortedDictionary<string, BaselineMetric> Metrics { get; set; } = new(StringComparer.Ordinal);
}

/// <summary>The environment a baseline was recorded in.</summary>
public sealed class BaselineEnvironment
{
    /// <summary>Mountaineer version.</summary>
    [JsonPropertyName("mountaineerVersion")]
    public string MountaineerVersion { get; set; } = "";

    /// <summary>Runtime, such as <c>.NET 10.0</c>.</summary>
    [JsonPropertyName("runtime")]
    public string Runtime { get; set; } = "";

    /// <summary>Runtime identifier, such as <c>linux-x64</c>.</summary>
    [JsonPropertyName("os")]
    public string Os { get; set; } = "";
}

/// <summary>Trial settings in a baseline.</summary>
public sealed class BaselineTrial
{
    /// <summary>Number of runs.</summary>
    [JsonPropertyName("runs")]
    public int Runs { get; set; }

    /// <summary>Seed source description.</summary>
    [JsonPropertyName("seeds")]
    public IReadOnlyDictionary<string, object>? Seeds { get; set; }

    /// <summary>Stop rule description.</summary>
    [JsonPropertyName("stop")]
    public IReadOnlyDictionary<string, object>? Stop { get; set; }

    /// <summary>Objective direction.</summary>
    [JsonPropertyName("objective")]
    public string Objective { get; set; } = "";

    /// <summary><c>sha256:</c> hash of runs, seeds, stop rule and objective.</summary>
    [JsonPropertyName("configHash")]
    public string ConfigHash { get; set; } = "";
}

/// <summary>One tracked metric in a baseline.</summary>
public sealed class BaselineMetric
{
    /// <summary>The recorded value.</summary>
    [JsonPropertyName("value")]
    public double Value { get; set; }

    /// <summary>The tolerance: one of <c>absolute</c> or <c>relative</c>.</summary>
    [JsonPropertyName("tolerance")]
    public Dictionary<string, double> Tolerance { get; set; } = new();

    /// <summary><c>higherIsBetter</c> or <c>lowerIsBetter</c>.</summary>
    [JsonPropertyName("direction")]
    public string Direction { get; set; } = "";

    /// <summary>Whether the metric depends on wall-clock time. Omitted when false.</summary>
    [JsonPropertyName("timeBased")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool TimeBased { get; set; }

    internal Tolerance ParsedTolerance() =>
        Tolerance.TryGetValue("relative", out var r) ? Testing.Tolerance.Relative(r)
        : Tolerance.TryGetValue("absolute", out var a) ? Testing.Tolerance.Absolute(a)
        : throw new FormatException("A baseline tolerance needs 'absolute' or 'relative'.");

    internal MetricDirection ParsedDirection() => Direction switch
    {
        "higherIsBetter" => MetricDirection.HigherIsBetter,
        "lowerIsBetter" => MetricDirection.LowerIsBetter,
        _ => throw new FormatException($"Unknown baseline direction '{Direction}'."),
    };
}
