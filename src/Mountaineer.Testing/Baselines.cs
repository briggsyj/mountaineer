// Copyright (C) 2026 Mountaineer contributors
// SPDX-License-Identifier: LGPL-3.0-only

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace Mountaineer.Testing;

/// <summary>How a baseline check turned out.</summary>
public enum BaselineOutcome
{
    /// <summary>Every tracked metric is within tolerance.</summary>
    Passed,

    /// <summary>At least one metric is better than the baseline and none regressed. Passes; consider updating the baseline.</summary>
    Improved,

    /// <summary>At least one metric's whole confidence interval is worse than the baseline minus tolerance. Fails.</summary>
    Regressed,

    /// <summary>No baseline existed, so one was recorded. Fails until it is reviewed and committed.</summary>
    Created,

    /// <summary>The trial settings or tracked metrics differ from the baseline's. Fails without comparing.</summary>
    Mismatched,

    /// <summary>The baseline was rewritten because <c>MOUNTAINEER_UPDATE_BASELINES</c> matched it. Passes.</summary>
    Updated,
}

/// <summary>How one metric compared.</summary>
public enum MetricOutcome
{
    /// <summary>Within tolerance.</summary>
    Passed,

    /// <summary>Better than the baseline.</summary>
    Improved,

    /// <summary>Worse than the baseline minus tolerance.</summary>
    Regressed,

    /// <summary>Time-based metric skipped because the environment differs.</summary>
    Skipped,

    /// <summary>Not in the baseline file.</summary>
    Missing,
}

/// <summary>One metric's comparison.</summary>
/// <param name="Name">Metric name.</param>
/// <param name="Baseline">Baseline value, or NaN if missing.</param>
/// <param name="Current">Current value.</param>
/// <param name="Lower">Lower end of the current value's confidence interval.</param>
/// <param name="Upper">Upper end of the current value's confidence interval.</param>
/// <param name="Outcome">The outcome.</param>
public sealed record MetricComparison(string Name, double Baseline, double Current, double Lower, double Upper, MetricOutcome Outcome);

/// <summary>The result of a baseline check.</summary>
/// <param name="Name">Baseline name.</param>
/// <param name="Path">Baseline file path.</param>
/// <param name="Outcome">Overall outcome.</param>
/// <param name="Metrics">Per-metric comparisons (empty when created or mismatched).</param>
/// <param name="Message">Human-readable summary, including any suggestion to update.</param>
public sealed record BaselineReport(string Name, string Path, BaselineOutcome Outcome, IReadOnlyList<MetricComparison> Metrics, string Message)
{
    /// <summary>Gets whether the check fails the test.</summary>
    public bool Failed => Outcome is BaselineOutcome.Regressed or BaselineOutcome.Created or BaselineOutcome.Mismatched;
}

/// <summary>
/// Baseline storage and environment settings. Baselines live in <c>baselines/</c> next to the test
/// project unless <see cref="Folder"/>, <c>MOUNTAINEER_BASELINE_DIR</c> or <see cref="BaselineBuilder.InFolder"/> says otherwise.
/// </summary>
public static class Baselines
{
    /// <summary>Set to <c>1</c>, <c>true</c>, <c>all</c> or <c>*</c> to rewrite every baseline, or to comma-separated patterns such as <c>route-*</c>.</summary>
    public const string UpdateVariable = "MOUNTAINEER_UPDATE_BASELINES";

    /// <summary>Overrides the default baseline folder.</summary>
    public const string FolderVariable = "MOUNTAINEER_BASELINE_DIR";

    /// <summary>Where proposed baselines are written (for CI to upload as an artefact).</summary>
    public const string ArtifactVariable = "MOUNTAINEER_ARTIFACT_DIR";

    /// <summary>Markdown report file. Takes precedence over <c>GITHUB_STEP_SUMMARY</c>.</summary>
    public const string ReportVariable = "MOUNTAINEER_REPORT";

    /// <summary>GitHub Actions' job summary file.</summary>
    public const string GitHubSummaryVariable = "GITHUB_STEP_SUMMARY";

    private static readonly object ReportLock = new();

    private static readonly JsonSerializerOptions Json = new()
    {
        WriteIndented = true,
        NumberHandling = JsonNumberHandling.AllowNamedFloatingPointLiterals,
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    /// <summary>Overrides the default folder for every baseline in the process. <c>null</c> uses the default.</summary>
    public static string? Folder { get; set; }

    /// <summary>The folder baselines are read from and written to by default.</summary>
    /// <param name="callerFilePath">The calling test's source file, if known. Its project folder is preferred, because
    /// it does not depend on the build output layout.</param>
    public static string DefaultFolder(string? callerFilePath = null)
    {
        if (!string.IsNullOrEmpty(Folder))
        {
            return Path.GetFullPath(Folder);
        }

        var fromEnvironment = Environment.GetEnvironmentVariable(FolderVariable);
        if (!string.IsNullOrEmpty(fromEnvironment))
        {
            return Path.GetFullPath(fromEnvironment);
        }

        // Prefer the project folder of the calling source file. It is independent of output settings such
        // as UseArtifactsOutput or --output. It is unavailable when the build maps source paths
        // (ContinuousIntegrationBuild), in which case the file does not exist here and we fall back.
        if (!string.IsNullOrEmpty(callerFilePath) && File.Exists(callerFilePath) && ProjectFolder(Path.GetDirectoryName(callerFilePath)!) is { } fromSource)
        {
            return Path.Combine(fromSource, "baselines");
        }

        // Otherwise walk up from the test assembly (bin/<config>/<tfm>/) to the folder holding the project file.
        if (ProjectFolder(AppContext.BaseDirectory) is { } fromBinaries)
        {
            return Path.Combine(fromBinaries, "baselines");
        }

        return Path.Combine(Directory.GetCurrentDirectory(), "baselines");
    }

    private static string? ProjectFolder(string start)
    {
        for (var dir = new DirectoryInfo(start); dir is not null; dir = dir.Parent)
        {
            if (dir.EnumerateFiles("*.csproj").Any() || dir.EnumerateFiles("*.fsproj").Any())
            {
                return dir.FullName;
            }
        }

        return null;
    }

    /// <summary>Gets whether <c>MOUNTAINEER_UPDATE_BASELINES</c> asks for <paramref name="name"/> to be rewritten.</summary>
    /// <param name="name">Baseline name.</param>
    public static bool UpdateRequested(string name)
    {
        var value = Environment.GetEnvironmentVariable(UpdateVariable);
        if (string.IsNullOrWhiteSpace(value))
        {
            return false;
        }

        value = value.Trim();
        if (value is "1" or "*" || value.Equals("true", StringComparison.OrdinalIgnoreCase) || value.Equals("all", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        return value.Split(new[] { ',', ';' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Any(pattern => Regex.IsMatch(name, "^" + Regex.Escape(pattern).Replace("\\*", ".*").Replace("\\?", ".") + "$", RegexOptions.IgnoreCase));
    }

    /// <summary>The <c>sha256:</c> hash of the settings that must match for a baseline comparison to be fair.</summary>
    /// <param name="settings">Trial settings.</param>
    public static string ConfigHash(TrialSettings settings)
    {
        var canonical = JsonSerializer.Serialize(new SortedDictionary<string, object>(StringComparer.Ordinal)
        {
            ["objective"] = settings.Objective.ToString(),
            ["runs"] = settings.Runs,
            ["seeds"] = settings.Seeds.Describe(),
            ["stop"] = DescribeStop(settings.Stop),
        });
        return "sha256:" + Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(canonical))).ToLowerInvariant();
    }

    internal static BaselineReport Check(TrialResult result, BaselineBuilder builder)
    {
        var metrics = builder.Resolve(result);
        var folder = builder.Folder is { } f ? Path.GetFullPath(f) : DefaultFolder(builder.CallerFilePath);
        var path = Path.Combine(folder, builder.Name + ".baseline.json");
        var current = Build(result, builder.Name, metrics);
        BaselineReport report;

        if (!File.Exists(path))
        {
            Write(path, current);
            Propose(current);
            report = new BaselineReport(builder.Name, path, BaselineOutcome.Created, Array.Empty<MetricComparison>(),
                $"Baseline created; review and commit it: {path}");
        }
        else if (UpdateRequested(builder.Name))
        {
            // Compare against the old file before overwriting it, so the report shows what moved.
            var previous = Read(path);
            var comparisons = Compare(result, metrics, previous, builder.ConfidenceLevel, current.Environment);
            Write(path, current);
            report = new BaselineReport(builder.Name, path, BaselineOutcome.Updated, comparisons,
                $"Baseline '{builder.Name}' updated ({UpdateVariable} is set): {path}");
        }
        else
        {
            report = CompareWithFile(result, builder, metrics, path, current);
        }

        WriteSummary(report);
        return report;
    }

    private static BaselineReport CompareWithFile(TrialResult result, BaselineBuilder builder, IReadOnlyList<TrackedMetric> metrics, string path, BaselineFile current)
    {
        var baseline = Read(path);
        var rewrite = $"If the change is intended, rerun locally with {UpdateVariable}={builder.Name} and commit the new file";

        if (baseline.Trial.ConfigHash != current.Trial.ConfigHash)
        {
            Propose(current);
            return new BaselineReport(builder.Name, path, BaselineOutcome.Mismatched, Array.Empty<MetricComparison>(),
                $"Baseline '{builder.Name}' no longer matches the trial settings (runs, seeds, stop rule or objective changed: " +
                $"baseline {baseline.Trial.ConfigHash}, trial {current.Trial.ConfigHash}), so the results were not compared. {rewrite}.");
        }

        var comparisons = Compare(result, metrics, baseline, builder.ConfidenceLevel, current.Environment);
        var regressed = comparisons.Where(c => c.Outcome == MetricOutcome.Regressed).ToArray();
        var missing = comparisons.Where(c => c.Outcome == MetricOutcome.Missing).ToArray();
        var improved = comparisons.Where(c => c.Outcome == MetricOutcome.Improved).ToArray();

        if (missing.Length > 0)
        {
            Propose(current);
            return new BaselineReport(builder.Name, path, BaselineOutcome.Mismatched, comparisons,
                $"Baseline '{builder.Name}' does not track {string.Join(", ", missing.Select(m => m.Name))}. {rewrite}.");
        }

        if (regressed.Length > 0)
        {
            Propose(current);
            var details = string.Join("; ", regressed.Select(c =>
            {
                var m = metrics.First(t => t.Name == c.Name);
                var file = baseline.Metrics[c.Name];
                var tolerance = file.ParsedTolerance();
                return $"{c.Name}: baseline {TrialAssertions.Num(c.Baseline)} ({file.Direction}, tolerance {tolerance}), " +
                       $"now {TrialAssertions.Num(c.Current)} ({TrialAssertions.Pct(builder.ConfidenceLevel)} interval {TrialAssertions.Num(c.Lower)} to {TrialAssertions.Num(c.Upper)})";
            }));
            return new BaselineReport(builder.Name, path, BaselineOutcome.Regressed, comparisons,
                $"Baseline '{builder.Name}' regressed: {details}. {rewrite}.");
        }

        if (improved.Length > 0)
        {
            Propose(current);
            var message = $"Baseline '{builder.Name}' improved: {string.Join(", ", improved.Select(c => $"{c.Name} {TrialAssertions.Num(c.Baseline)} → {TrialAssertions.Num(c.Current)}"))}. " +
                          $"Consider updating it with {UpdateVariable}={builder.Name}.";
            Console.WriteLine(message);
            return new BaselineReport(builder.Name, path, BaselineOutcome.Improved, comparisons, message);
        }

        return new BaselineReport(builder.Name, path, BaselineOutcome.Passed, comparisons, $"Baseline '{builder.Name}' matched.");
    }

    private static MetricComparison[] Compare(TrialResult result, IReadOnlyList<TrackedMetric> metrics, BaselineFile baseline, double confidence, BaselineEnvironment environment)
    {
        var sameEnvironment = baseline.Environment.Os == environment.Os && baseline.Environment.Runtime == environment.Runtime;
        var eps = result.Settings.Epsilon;
        return metrics.Select(metric =>
        {
            var value = metric.Select(result);
            if (!baseline.Metrics.TryGetValue(metric.Name, out var entry))
            {
                return new MetricComparison(metric.Name, double.NaN, value, value, value, MetricOutcome.Missing);
            }

            if ((metric.TimeBased || entry.TimeBased) && !sameEnvironment)
            {
                return new MetricComparison(metric.Name, entry.Value, value, value, value, MetricOutcome.Skipped);
            }

            var (lower, upper) = Statistics.BootstrapInterval(result.Records, sample => metric.Select(result.Resampled(sample)), confidence);
            lower = Math.Min(lower, value);
            upper = Math.Max(upper, value);
            // Asymmetric on purpose: a regression must clear the tolerance, so noise never fails a build, while an
            // improvement only has to clear the baseline value, because it merely suggests an update and never fails.
            var allowed = entry.ParsedTolerance().For(entry.Value);
            var outcome = entry.ParsedDirection() == MetricDirection.HigherIsBetter
                ? (upper < entry.Value - allowed - Testing.Compare.Slack(entry.Value, eps) ? MetricOutcome.Regressed
                    : lower > entry.Value + Testing.Compare.Slack(entry.Value, eps) ? MetricOutcome.Improved : MetricOutcome.Passed)
                : (lower > entry.Value + allowed + Testing.Compare.Slack(entry.Value, eps) ? MetricOutcome.Regressed
                    : upper < entry.Value - Testing.Compare.Slack(entry.Value, eps) ? MetricOutcome.Improved : MetricOutcome.Passed);
            return new MetricComparison(metric.Name, entry.Value, value, lower, upper, outcome);
        }).ToArray();
    }

    private static BaselineFile Build(TrialResult result, string name, IReadOnlyList<TrackedMetric> metrics)
    {
        var file = new BaselineFile
        {
            Name = name,
            CreatedUtc = DateTimeOffset.UtcNow,
            Environment = CurrentEnvironment(),
            Trial = new BaselineTrial
            {
                Runs = result.Settings.Runs,
                Seeds = result.Settings.Seeds.Describe(),
                Stop = DescribeStop(result.Settings.Stop),
                Objective = result.Settings.Objective.ToString().ToLowerInvariant(),
                ConfigHash = ConfigHash(result.Settings),
            },
        };

        foreach (var metric in metrics)
        {
            file.Metrics[metric.Name] = new BaselineMetric
            {
                Value = metric.Select(result),
                Tolerance = new Dictionary<string, double> { [metric.Tolerance.IsRelative ? "relative" : "absolute"] = metric.Tolerance.Amount },
                Direction = metric.Direction == MetricDirection.HigherIsBetter ? "higherIsBetter" : "lowerIsBetter",
                TimeBased = metric.TimeBased,
            };
        }

        return file;
    }

    internal static BaselineEnvironment CurrentEnvironment()
    {
        var version = typeof(IProblem<>).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? "unknown";
        var plus = version.IndexOf('+');
        return new BaselineEnvironment
        {
            MountaineerVersion = plus >= 0 ? version[..plus] : version,
            Runtime = $".NET {Environment.Version.Major}.{Environment.Version.Minor}",
            Os = PortableOs(),
        };
    }

    // Portable form such as linux-x64, so distro-specific runtime identifiers (ubuntu.24.04-x64) still match.
    private static string PortableOs()
    {
        var os = OperatingSystem.IsWindows() ? "win"
            : OperatingSystem.IsMacOS() ? "osx"
            : OperatingSystem.IsLinux() ? "linux"
            : OperatingSystem.IsFreeBSD() ? "freebsd"
            : "unknown";
        return $"{os}-{RuntimeInformation.OSArchitecture.ToString().ToLowerInvariant()}";
    }

    private static IReadOnlyDictionary<string, object> DescribeStop(Stop stop)
    {
        var d = new SortedDictionary<string, object>(StringComparer.Ordinal);
        if (stop.MaxIterations is { } i)
        {
            d["iterations"] = i;
        }

        if (stop.TimeLimit is { } t)
        {
            d["timeLimitMs"] = t.TotalMilliseconds;
        }

        if (stop.TargetScore is { } s)
        {
            d["targetScore"] = s;
        }

        if (stop.NoImprovementLimit is { } n)
        {
            d["noImprovement"] = n;
        }

        return d;
    }

    private static BaselineFile Read(string path) =>
        JsonSerializer.Deserialize<BaselineFile>(File.ReadAllText(path), Json) ?? throw new FormatException($"Empty baseline file: {path}");

    private static void Write(string path, BaselineFile file)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, JsonSerializer.Serialize(file, Json) + "\n");
    }

    private static void Propose(BaselineFile file)
    {
        var folder = Environment.GetEnvironmentVariable(ArtifactVariable);
        if (!string.IsNullOrEmpty(folder))
        {
            Write(Path.Combine(Path.GetFullPath(folder), file.Name + ".baseline.json"), file);
        }
    }

    private static void WriteSummary(BaselineReport report)
    {
        var target = Environment.GetEnvironmentVariable(ReportVariable);
        if (string.IsNullOrEmpty(target))
        {
            target = Environment.GetEnvironmentVariable(GitHubSummaryVariable);
        }

        if (string.IsNullOrEmpty(target))
        {
            return;
        }

        var md = new StringBuilder();
        md.AppendLine(CultureInfo.InvariantCulture, $"### Baseline `{report.Name}`: {report.Outcome.ToString().ToLowerInvariant()}");
        md.AppendLine();
        if (report.Metrics.Count > 0)
        {
            md.AppendLine("| Metric | Baseline | Current | Change | Result |");
            md.AppendLine("| --- | ---: | ---: | ---: | --- |");
            foreach (var m in report.Metrics)
            {
                var change = double.IsNaN(m.Baseline) || m.Baseline == 0 || double.IsInfinity(m.Current)
                    ? "–"
                    : ((m.Current - m.Baseline) / Math.Abs(m.Baseline)).ToString("+0.0%;-0.0%;0.0%", CultureInfo.InvariantCulture);
                md.AppendLine(CultureInfo.InvariantCulture, $"| {m.Name} | {TrialAssertions.Num(m.Baseline)} | {TrialAssertions.Num(m.Current)} | {change} | {m.Outcome.ToString().ToLowerInvariant()} |");
            }

            md.AppendLine();
        }

        md.AppendLine(report.Message);
        md.AppendLine();

        lock (ReportLock)
        {
            var dir = Path.GetDirectoryName(Path.GetFullPath(target));
            if (!string.IsNullOrEmpty(dir))
            {
                Directory.CreateDirectory(dir);
            }

            File.AppendAllText(target, md.ToString());
        }
    }
}
