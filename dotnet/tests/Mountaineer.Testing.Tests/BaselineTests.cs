// Copyright (C) 2026 Mountaineer contributors
// SPDX-License-Identifier: LGPL-3.0-only

using System;
using System.IO;
using System.Linq;
using System.Text.Json.Nodes;
using Xunit;

namespace Mountaineer.Testing.Tests;

/// <summary>Spec: baseline matching, missing baseline, file format, deliberate updates, CI reporting.</summary>
[Collection("Environment")]
public sealed class BaselineTests : IDisposable
{
    private readonly EnvScope _env = new();

    public void Dispose() => _env.Dispose();

    /// <summary>Scores spread around <paramref name="centre"/>; evaluations around <paramref name="evaluations"/>.</summary>
    private static TrialResult Trial(double centre, double evaluations = 1_000, int runs = 100, long iterations = 5_000) =>
        Testing.Trial.Of(Fake.Scores(s => centre + (s % 10) - 4.5, s => (long)(evaluations + (s % 7) * 10)))
            .Runs(runs)
            .StopAfter(iterations: iterations)
            .Run();

    private static void Track(BaselineBuilder b) => b
        .Track(m => m.MedianScore, Tolerance.Relative(0.02))
        .Track(m => m.Evaluations.P90, Tolerance.Relative(0.10));

    private void Record(string name, TrialResult result)
    {
        var ex = Assert.Throws<TrialAssertionException>(() => result.Should().MatchBaseline(name, Track));
        Assert.StartsWith("Baseline created; review and commit it", ex.Message);
    }

    [Fact]
    public void Missing_baseline_is_written_and_the_test_fails()
    {
        var path = _env.BaselinePath("route-sa");
        Assert.False(File.Exists(path));

        Record("route-sa", Trial(100));

        Assert.True(File.Exists(path));
        Trial(100).Should().MatchBaseline("route-sa", Track); // passes once it exists
    }

    [Fact]
    public void Baseline_file_records_every_field()
    {
        Record("format", Trial(100));
        var json = JsonNode.Parse(File.ReadAllText(_env.BaselinePath("format")))!;

        Assert.Equal(1, (int)json["schemaVersion"]!);
        Assert.Equal("format", (string)json["name"]!);
        Assert.True(DateTimeOffset.Parse((string)json["createdUtc"]!) > DateTimeOffset.UtcNow.AddMinutes(-5));
        Assert.NotNull((string?)json["environment"]!["mountaineerVersion"]);
        Assert.StartsWith(".NET ", (string)json["environment"]!["runtime"]!);
        Assert.False(string.IsNullOrEmpty((string?)json["environment"]!["os"]));
        Assert.Equal(100, (int)json["trial"]!["runs"]!);
        Assert.Equal("sequential", (string)json["trial"]!["seeds"]!["kind"]!);
        Assert.Equal(1, (int)json["trial"]!["seeds"]!["start"]!);
        Assert.Equal(5_000, (int)json["trial"]!["stop"]!["iterations"]!);
        Assert.StartsWith("sha256:", (string)json["trial"]!["configHash"]!);
        Assert.Equal(100.0, (double)json["metrics"]!["medianScore"]!["value"]!);
        Assert.Equal(0.02, (double)json["metrics"]!["medianScore"]!["tolerance"]!["relative"]!);
        Assert.Equal("lowerIsBetter", (string)json["metrics"]!["medianScore"]!["direction"]!);
        Assert.NotNull(json["metrics"]!["evaluationsP90"]);
    }

    [Fact]
    public void Improved_metric_passes_and_suggests_an_update()
    {
        Record("improve", Trial(100));

        var assertions = Trial(80).Should().MatchBaseline("improve", Track);

        var report = assertions.BaselineReports.Single();
        Assert.Equal(BaselineOutcome.Improved, report.Outcome);
        Assert.Contains("Consider updating", report.Message);
        Assert.Equal(MetricOutcome.Improved, report.Metrics.Single(m => m.Name == "medianScore").Outcome);
    }

    [Fact]
    public void Regressed_metric_fails()
    {
        Record("regress", Trial(100));

        var ex = Assert.Throws<TrialAssertionException>(() => Trial(120).Should().MatchBaseline("regress", Track));

        Assert.Contains("regressed", ex.Message);
        Assert.Contains("medianScore", ex.Message);
        Assert.Contains("MOUNTAINEER_UPDATE_BASELINES=regress", ex.Message);
    }

    [Fact]
    public void Noise_within_the_interval_does_not_fail()
    {
        Record("noise", Trial(100));

        // The median moved by 2.5%, beyond the 2% tolerance, but the bootstrap interval still overlaps it.
        var report = Trial(102.5).Should().MatchBaseline("noise", Track).BaselineReports.Single();

        var median = report.Metrics.Single(m => m.Name == "medianScore");
        Assert.True(median.Current > 102);
        Assert.True(median.Lower <= 102);
        Assert.Equal(MetricOutcome.Passed, median.Outcome);
        Assert.False(report.Failed);
    }

    [Fact]
    public void Higher_is_better_metrics_regress_downwards()
    {
        var good = Testing.Trial.Of(Fake.Scores(s => 0)).Runs(100).TargetScore(0).Run();
        var ex = Assert.Throws<TrialAssertionException>(() => good.Should().MatchBaseline("rate", b => b.Track(m => m.SuccessRate, Tolerance.Absolute(0.03))));
        Assert.StartsWith("Baseline created", ex.Message);

        var worse = Testing.Trial.Of(Fake.Scores(s => s % 5 == 0 ? 1 : 0)).Runs(100).TargetScore(0).Run();
        ex = Assert.Throws<TrialAssertionException>(() => worse.Should().MatchBaseline("rate", b => b.Track(m => m.SuccessRate, Tolerance.Absolute(0.03))));
        Assert.Contains("successRate", ex.Message);
        Assert.Contains("higherIsBetter", ex.Message);
    }

    [Fact]
    public void Changed_trial_settings_are_reported_instead_of_compared()
    {
        Record("settings", Trial(100));

        var ex = Assert.Throws<TrialAssertionException>(() => Trial(100, iterations: 9_999).Should().MatchBaseline("settings", Track));
        Assert.Contains("no longer matches the trial settings", ex.Message);

        ex = Assert.Throws<TrialAssertionException>(() => Trial(100, runs: 80).Should().MatchBaseline("settings", Track));
        Assert.Contains("no longer matches the trial settings", ex.Message);
    }

    [Fact]
    public void Time_metrics_are_skipped_in_a_different_environment()
    {
        void TrackTime(BaselineBuilder b) => b
            .Track(m => m.MedianScore, Tolerance.Relative(0.02))
            .Track(m => m.Durations.Median, Tolerance.Relative(0.10));

        var result = Trial(100);
        Assert.Throws<TrialAssertionException>(() => result.Should().MatchBaseline("env", TrackTime));

        // Same environment: a much slower recorded time would count as an improvement now.
        var path = _env.BaselinePath("env");
        var json = JsonNode.Parse(File.ReadAllText(path))!;
        json["metrics"]!["durationsMedian"]!["value"] = 1e9;
        File.WriteAllText(path, json.ToJsonString());
        var same = result.Should().MatchBaseline("env", TrackTime).BaselineReports.Single();
        Assert.Equal(MetricOutcome.Improved, same.Metrics.Single(m => m.Name == "durationsMedian").Outcome);

        // Different OS: the time metric is skipped; the score is still compared.
        json["environment"]!["os"] = "some-other-os";
        File.WriteAllText(path, json.ToJsonString());
        var other = result.Should().MatchBaseline("env", TrackTime).BaselineReports.Single();
        Assert.Equal(MetricOutcome.Skipped, other.Metrics.Single(m => m.Name == "durationsMedian").Outcome);
        Assert.Equal(MetricOutcome.Passed, other.Metrics.Single(m => m.Name == "medianScore").Outcome);
    }

    [Fact]
    public void Selective_update_rewrites_only_matching_baselines()
    {
        Record("route-a", Trial(100));
        Record("route-b", Trial(100));
        Record("other", Trial(100));

        _env.Set(Baselines.UpdateVariable, "route-*");
        Trial(150).Should().MatchBaseline("route-a", Track);
        Trial(150).Should().MatchBaseline("route-b", Track);
        Assert.Throws<TrialAssertionException>(() => Trial(150).Should().MatchBaseline("other", Track));

        double Median(string name) => (double)JsonNode.Parse(File.ReadAllText(_env.BaselinePath(name)))!["metrics"]!["medianScore"]!["value"]!;
        Assert.Equal(150, Median("route-a"));
        Assert.Equal(150, Median("route-b"));
        Assert.Equal(100, Median("other"));

        Assert.True(Baselines.UpdateRequested("route-x"));
        Assert.False(Baselines.UpdateRequested("router"));
    }

    [Fact]
    public void Update_report_compares_against_the_old_baseline()
    {
        Record("moved", Trial(100));
        _env.Set(Baselines.UpdateVariable, "moved");

        var report = Trial(150).Should().MatchBaseline("moved", Track).BaselineReports.Single();

        Assert.Equal(BaselineOutcome.Updated, report.Outcome);
        var median = report.Metrics.Single(m => m.Name == "medianScore");
        Assert.Equal(100, median.Baseline);
        Assert.Equal(150, median.Current);
    }

    [Fact]
    public void Custom_metrics_need_an_explicit_direction()
    {
        var result = Trial(100);
        var ex = Assert.Throws<ArgumentException>(() => result.Should().MatchBaseline("custom", b => b.Track(m => m.Scores.Max - m.Scores.Min, Tolerance.Absolute(1), name: "wins")));
        Assert.Contains("direction", ex.Message);

        Assert.Throws<TrialAssertionException>(() => result.Should().MatchBaseline("custom", b => b.Track(m => m.Scores.Max - m.Scores.Min, Tolerance.Absolute(1), MetricDirection.HigherIsBetter, name: "wins")));
        var json = JsonNode.Parse(File.ReadAllText(_env.BaselinePath("custom")))!;
        Assert.Equal("higherIsBetter", (string)json["metrics"]!["wins"]!["direction"]!);
    }

    [Fact]
    public void Default_folder_prefers_the_calling_source_files_project()
    {
        _env.Set(Baselines.FolderVariable, null);
        var source = Path.Combine(_env.Folder, "proj", "Sub", "MyTests.cs");
        Directory.CreateDirectory(Path.GetDirectoryName(source)!);
        File.WriteAllText(source, "");
        File.WriteAllText(Path.Combine(_env.Folder, "proj", "Proj.csproj"), "<Project />");

        Assert.Equal(Path.Combine(_env.Folder, "proj", "baselines"), Baselines.DefaultFolder(source));

        // A mapped path that doesn't exist on disk (ContinuousIntegrationBuild) falls back to the binaries.
        Assert.EndsWith(Path.Combine("Mountaineer.Testing.Tests", "baselines"), Baselines.DefaultFolder("/_/tests/Missing.cs"));
    }

    [Fact]
    public void Update_all_values_are_recognised()
    {
        foreach (var value in new[] { "1", "true", "all", "*" })
        {
            _env.Set(Baselines.UpdateVariable, value);
            Assert.True(Baselines.UpdateRequested("anything"));
        }

        _env.Set(Baselines.UpdateVariable, null);
        Assert.False(Baselines.UpdateRequested("anything"));
    }

    [Fact]
    public void Without_the_update_variable_existing_baselines_are_never_rewritten()
    {
        Record("ci", Trial(100));
        var before = File.ReadAllText(_env.BaselinePath("ci"));

        Assert.Throws<TrialAssertionException>(() => Trial(150).Should().MatchBaseline("ci", Track));
        Trial(60).Should().MatchBaseline("ci", Track);

        Assert.Equal(before, File.ReadAllText(_env.BaselinePath("ci")));
    }

    [Fact]
    public void Github_summary_and_artifact_folder_receive_reports_and_proposals()
    {
        var summary = Path.Combine(_env.Folder, "summary.md");
        var artifacts = Path.Combine(_env.Folder, "proposals");
        Record("report", Trial(100));

        _env.Set(Baselines.GitHubSummaryVariable, summary);
        _env.Set(Baselines.ArtifactVariable, artifacts);
        Assert.Throws<TrialAssertionException>(() => Trial(130).Should().MatchBaseline("report", Track));

        var markdown = File.ReadAllText(summary);
        Assert.Contains("### Baseline `report`: regressed", markdown);
        Assert.Contains("| Metric | Baseline | Current | Change | Result |", markdown);
        Assert.Contains("| medianScore | 100 | 130 | +30.0% | regressed |", markdown);
        Assert.True(File.Exists(Path.Combine(artifacts, "report.baseline.json")));

        // MOUNTAINEER_REPORT takes precedence over GITHUB_STEP_SUMMARY.
        var custom = Path.Combine(_env.Folder, "custom.md");
        _env.Set(Baselines.ReportVariable, custom);
        Trial(100).Should().MatchBaseline("report", Track);
        Assert.Contains("matched", File.ReadAllText(custom));
    }

    [Fact]
    public void Default_metrics_and_names()
    {
        var result = Testing.Trial.Of(Fake.Scores(s => s % 3)).Runs(100).TargetScore(0).Named("named-trial").Run();
        Assert.Throws<TrialAssertionException>(() => result.Should().MatchBaseline());

        var json = JsonNode.Parse(File.ReadAllText(_env.BaselinePath("named-trial")))!;
        var metrics = json["metrics"]!.AsObject().Select(p => p.Key).ToArray();
        Assert.Equal(new[] { "evaluationsMedian", "medianScore", "successRate" }, metrics);
        Assert.Equal("higherIsBetter", (string)json["metrics"]!["successRate"]!["direction"]!);
    }

    [Fact]
    public void Folder_is_configurable()
    {
        var custom = Path.Combine(_env.Folder, "elsewhere");
        Assert.Throws<TrialAssertionException>(() => Trial(100).Should().MatchBaseline("moved", b => Track(b.InFolder(custom))));
        Assert.True(File.Exists(Path.Combine(custom, "moved.baseline.json")));

        Baselines.Folder = Path.Combine(_env.Folder, "global");
        try
        {
            Assert.Equal(Path.GetFullPath(Baselines.Folder), Baselines.DefaultFolder());
        }
        finally
        {
            Baselines.Folder = null;
        }
    }

    [Fact]
    public void Default_folder_is_next_to_the_test_project()
    {
        _env.Set(Baselines.FolderVariable, null);
        var folder = Baselines.DefaultFolder();
        Assert.EndsWith(Path.Combine("Mountaineer.Testing.Tests", "baselines"), folder);
    }
}
