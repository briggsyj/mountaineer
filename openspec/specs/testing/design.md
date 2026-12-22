# Mountaineer.Testing design

_18 December 2026. Implemented except the adapters; see Implementation decisions._

The normative requirements are in [spec.md](spec.md). This document holds the design detail behind them: API sketches, file format, CI workflow and open questions.

## Overview

Mountaineer.Testing is a companion NuGet package that lets you write normal unit tests about how well a hill-climbing algorithm performs, not just whether it runs. Hill climbers are random, so a single run proves little. This package runs an algorithm many times and lets you assert on the results as a group.

It has two parts:

| Part | What it is, in plain terms | Question it answers |
| --- | --- | --- |
| 1. Statistical runner and assertions | Runs your algorithm N times with fixed seeds, collects the scores and timings, and lets you write pass/fail checks on the totals. | “Is this algorithm good enough?” |
| 2. Regression baselines | Saves the runner’s results to a file in your repo, then compares future runs against it in CI. | “Did my latest change make it worse?” |

Optional extras for xUnit and NUnit are a nice-to-have, covered only where they make parts 1 and 2 easier to use.

**Status:** implemented in `dotnet/src/Mountaineer.Testing` (v0.1.0, not yet published). The optional xUnit and NUnit adapters are not built yet. Decisions taken during implementation are under [Implementation decisions](#implementation-decisions).

**Out of scope:** a built-in suite of benchmark problems (such as Rastrigin or TSP instances). Users bring their own problems.

**Glossary**

- **Run:** one full execution of the algorithm from start to stop, using one seed.
- **Seed:** the number that fixes the random number generator, so a run can be repeated exactly.
- **Trial:** a set of N runs of the same algorithm on the same problem.
- **Success:** a run whose best score lands within a set distance of the known optimum (or passes a target score).
- **Baseline:** a saved summary of a trial, used as the reference for later trials.

## Part 1: Statistical runner and quality assertions

The runner executes one algorithm on one problem N times, each with its own seed, and returns a summary you can assert on. Same seeds in, same numbers out, so results are repeatable on any machine.

### How it works

1. You give it a factory that builds a fresh algorithm, the problem, and run settings (N, seeds, stop rule).
2. It runs N times, in parallel by default, recording each run’s best score, iterations used, time taken and whether it succeeded.
3. It returns a `TrialResult`: the per-run records plus the summary metrics below.
4. You chain fluent assertions on that result. A failed assertion throws, so it works in any test framework.

### Metrics collected

| Metric | Meaning |
| --- | --- |
| Success rate | Share of runs that hit the target (for example, within 1% of the optimum). |
| Best score | Best result across all runs. |
| Median score | Middle result. Used instead of the mean because one bad run can skew a mean. |
| Score percentiles | p10 and p90, to show the spread. |
| Iterations to converge | Median and p90 of iterations until the run first hit the target. |
| Time to converge | Median and p90 wall-clock time. Reported, but off by default in assertions because it varies by machine. |
| Evaluations | Number of objective-function calls, a machine-independent cost measure. |

### API sketch

Aligned with the core API: a trial wraps a function that runs one struct-generic search and returns its `SearchResult`, using the seed and stop rule the trial hands it.

```csharp
var result = await Trial
    .Of(ctx =>
    {
        var problem = new Route(cities);
        var tour = problem.NewTour();
        return HillClimbing.SteepestAscent(ref problem, ref tour, new ClimbOptions { Seed = ctx.Seed, Stop = ctx.Stop });
    })
    .Runs(100)
    .Seeds(SeedSource.Sequential(start: 1))
    .StopAfter(iterations: 10_000)
    .TargetScore(1_010)              // or .SuccessWhen(r => r.BestScore <= knownOptimum * 1.01)
    .RunAsync();

result.Should()
    .HaveSuccessRate(atLeast: 0.95)
    .HaveMedianScore(atMost: 1_050)
    .ConvergeWithin(iterations: 5_000, percentile: 90);
```

### Core types

- `Trial`: fluent builder that configures and starts a trial.
- `TrialResult`: the summary metrics plus a list of `RunRecord`.
- `RunRecord`: seed, best score, iterations, evaluations, duration, success flag.
- `TrialAssertions`: the `Should()` chain. Each check reports the expected value, the actual value and the confidence bound used.
- `SeedSource`: `Sequential`, `Fixed(int[])` or `Random` (random seeds are printed on failure so you can replay them).

### Failure messages

A failure says what was expected, what happened, and which seeds failed, for example: “Expected success rate ≥ 95% (lower bound at 95% confidence); observed 91/100 runs (lower bound 84.0%). Failing seeds: 7, 19, 33…”. Rerunning one seed should reproduce that run exactly.

## Part 2: Regression baselines

A baseline is a JSON file, committed to your repo, that records what a trial achieved last time. Later runs compare against it and fail if quality or cost got worse by more than an allowed tolerance. It catches the change that quietly makes an algorithm 10% worse while every existing test still passes.

### How it works

1. A test runs a trial and calls `MatchBaseline("route-steepest-100")`.
2. If no baseline file exists, the test records one and fails with “Baseline created; review and commit it”. This stops a missing file from passing silently in CI.
3. If a baseline exists, each tracked metric is compared using the tolerances stored in the file.
4. The result is pass, regressed (fail) or improved (pass, with a note suggesting you update the baseline).

### API sketch

```csharp
result.Should().MatchBaseline("route-steepest-100", b => b
    .Track(m => m.SuccessRate, tolerance: Tolerance.Absolute(0.03))
    .Track(m => m.MedianScore, tolerance: Tolerance.Relative(0.02))
    .Track(m => m.Evaluations.P90, tolerance: Tolerance.Relative(0.10)));
```

Baselines are stored at `baselines/<name>.baseline.json` next to the test project by default. The folder is configurable.

### File format

```json
{
  "schemaVersion": 1,
  "name": "route-steepest-100",
  "createdUtc": "2026-12-18T09:00:00Z",
  "environment": {
    "mountaineerVersion": "0.3.0",
    "runtime": ".NET 10.0",
    "os": "linux-x64"
  },
  "trial": {
    "runs": 100,
    "seeds": { "kind": "sequential", "start": 1 },
    "stop": { "iterations": 10000 },
    "configHash": "sha256:4f1c…"
  },
  "metrics": {
    "successRate":   { "value": 0.97, "tolerance": { "absolute": 0.03 }, "direction": "higherIsBetter" },
    "medianScore":   { "value": 1021.4, "tolerance": { "relative": 0.02 }, "direction": "lowerIsBetter" },
    "evaluationsP90": { "value": 48210, "tolerance": { "relative": 0.10 }, "direction": "lowerIsBetter" }
  }
}
```

Key fields:

- **configHash:** a hash of the trial settings. If you change N, seeds or the stop rule, the baseline no longer matches and the test says so, instead of comparing unlike results.
- **direction:** which way counts as worse, so improvements never fail a build.
- **environment:** recorded for context only. Time-based metrics are skipped when the OS or runtime differs.

### Updating baselines

Baselines change only on purpose, through a reviewed commit.

- **Locally:** set `MOUNTAINEER_UPDATE_BASELINES=1` (or pass `--update-baselines` to a small `dotnet` tool) and run the tests. Files are rewritten and the diff shows exactly what moved.
- **Selective update:** `MOUNTAINEER_UPDATE_BASELINES=route-*` updates only matching names.
- **In CI:** never written automatically. CI can upload the would-be baseline as a build artefact so you can download and commit it.
- **Review:** a baseline change shows up in the pull request diff, so reviewers see “median score 1021 → 1098” next to the code that caused it.

## Avoiding flaky tests

Tests stay stable through two layers: fixed seeds make each run repeatable, and confidence bounds stop a small sample from passing or failing by luck.

### Where flakiness comes from

| Source | Mitigation |
| --- | --- |
| Random seeds differ between runs | Fixed seeds by default. Random seeds are opt-in and always printed. |
| A small code change reshuffles the random stream | Assertions use confidence bounds, not raw numbers, so a fair algorithm still passes with different seeds. |
| Parallel runs finish in a different order | Each run owns its RNG and results are sorted by seed before aggregation. |
| Floating-point differences across CPUs or runtimes | Score comparisons use a small epsilon. Baselines store the environment. |
| Wall-clock time varies by machine and load | Time is reported but not asserted by default. Evaluations and iterations are the default cost metrics. |

### Statistical rules

- **Success rate:** asserted on the lower bound of a Wilson score interval at 95% confidence, not on the observed rate. “≥ 95% success” passes only if the data supports it.
- **Median and percentiles:** asserted on a bootstrap confidence interval (1,000 resamples, seeded) around the statistic.
- **Sample size check:** if N is too small for the claim to be provable, the runner fails fast with a message such as “Proving ≥ 95% at 95% confidence needs at least 73 runs with zero failures”. (With zero failures the Wilson lower bound is n / (n + z²), so 95% at z = 1.96 needs 73 runs. The earlier figure of 59 came from the exact one-sided binomial bound, which the assertion does not use.)
- **Baseline comparison:** a metric counts as regressed only if the whole confidence interval is worse than the baseline value minus tolerance. Noise inside the interval is not a failure.
- **Confidence level:** 95% by default, configurable per assertion. Higher confidence means fewer false failures but needs more runs.

### Guidance for users

- Start with N = 100 for quality tests. It runs fast for typical problems and gives a success-rate bound within about ±4 percentage points. Proving a 95% success rate needs at least 73 runs.
- Prefer iterations or evaluations over time for anything asserted.
- Put expensive trials behind a test category (for example `[Trait("Category", "Quality")]`) so they can run on a separate CI job.

## CI workflow

Quality and baseline tests run as a separate CI job so the fast unit tests stay fast. Baselines are only ever read in CI, never written.

1. **Unit tests** run on every push as normal.
2. **Quality job** runs tests in the `Quality` category on every pull request, on one fixed OS and runtime so results are comparable.
3. **Compare:** each `MatchBaseline` check reads the committed JSON and fails the job on a regression.
4. **Report:** the job writes a Markdown summary (metric, baseline, current, change, pass/fail) to the CI job summary, and uploads proposed baseline files as an artefact.
5. **Update:** if a regression is intended, the author downloads the artefact or reruns locally with `MOUNTAINEER_UPDATE_BASELINES=1`, then commits the new baseline in the same pull request.

### Example (GitHub Actions)

```yaml
quality:
  runs-on: ubuntu-latest
  env:
    MOUNTAINEER_ARTIFACT_DIR: ./baseline-proposals
  steps:
    - uses: actions/checkout@v4
    - uses: actions/setup-dotnet@v4
      with: { dotnet-version: '10.0.x' }
    - run: dotnet test --filter Category=Quality
    - uses: actions/upload-artifact@v4
      if: always()
      with: { name: baseline-proposals, path: ./baseline-proposals }
```

The package itself has no CI dependency. It writes the summary to `GITHUB_STEP_SUMMARY` when that variable exists (or `MOUNTAINEER_REPORT` if set) and proposals to `MOUNTAINEER_ARTIFACT_DIR`, so it works the same in Azure DevOps, GitLab or locally.

## Nice-to-have: xUnit and NUnit adapters

The core package works in any test framework because assertions just throw. Adapters are thin optional packages that remove boilerplate and improve output. Only features that directly serve parts 1 and 2 are included.

| Feature | What it does | Serves |
| --- | --- | --- |
| `[Trial]` attribute | Declares a quality test and its run count, seeds and category in one line, instead of building the trial by hand. | Part 1 |
| Native assertion exceptions | Throws the framework’s own failure type so IDEs show a clean message, not a stack trace. | Part 1 |
| Test output logging | Writes the per-run table and failing seeds to `ITestOutputHelper` (xUnit) or `TestContext.Out` (NUnit). | Part 1 |
| Auto category | Tags quality and baseline tests with `Category=Quality` so CI can filter them. | Parts 1 and 2 |
| Baseline naming | Uses the test’s class and method name as the baseline name, so you don’t name files by hand. | Part 2 |

Packages: `Mountaineer.Testing.Xunit` and `Mountaineer.Testing.NUnit`. MSTest is left out unless asked for.

Not built yet (see Implementation decisions). Planned shape:

```csharp
[Trial(Runs = 100, Seed = 1)]
public async Task SteepestAscent_FindsNearOptimalRoute(TrialBuilder trial)
{
    var result = await trial.Of(() => new SteepestAscent<Route>(settings)).On(problem).RunAsync();
    result.Should().HaveSuccessRate(atLeast: 0.95).MatchBaseline(); // name taken from the test
}
```

Explicitly not included: custom test runners, IDE plugins, and parallel scheduling across tests.

## Open questions

Resolved with a default during implementation (December 2026). Each can be revisited through an OpenSpec change.

- [x] What do Mountaineer’s core interfaces look like? **Aligned:** a trial wraps `Func<TrialContext, SearchResult>`; `RunRecord` maps directly from `SearchResult`.
- [x] Should the runner support minimising and maximising? **Both**, through `.Objective(...)` using the core `Objective` enum (default minimise). It must match the algorithm's options.
- [x] How is “success” defined when the optimum is unknown? **A target score (`.TargetScore(x)`) or any custom predicate (`.SuccessWhen(...)`).** “No worse than the baseline’s best” is left out; track the score in a baseline instead.
- [x] Should baselines store every run’s score? **Summary metrics only.** Comparisons use a bootstrap interval from the current run records against the baseline value, which needs no stored runs.
- [x] Is a 95% default confidence right? **95% by default,** configurable per assertion and per baseline (`b.Confidence(0.99)`).
- [x] Should a time-based assertion ever be allowed in CI? **Only when asked for explicitly** (`ConvergeWithinTime`). Time-based baseline metrics are skipped when the OS or runtime differs.
- [x] Ship the baseline update command as a `dotnet` tool? **Environment variable only** for now (`MOUNTAINEER_UPDATE_BASELINES`).
- [x] Which target frameworks? **.NET 8 and .NET 10**, the same as the core, which does not target .NET Standard 2.0.
- [x] Fluent assertion library or own chain? **Own minimal `Should()` chain;** no dependencies beyond the core package.

## Implementation decisions

| Area | Decision |
| --- | --- |
| Trial input | `Trial.Of(ctx => …)` takes a function that builds its own problem and state and runs one search with `ctx.Seed` and `ctx.Stop`. There is no `.On(problem)`: the function owns the problem, so runs share nothing. If every run returns an identical result the trial throws, because the seed was almost certainly ignored; `AllowIdenticalRuns()` opts out for deterministic algorithms. |
| Objective | Read from the runs' `SearchResult.Objective`, so the trial cannot disagree with the algorithm. `.Objective(...)` is optional; if set and the runs disagree, the trial throws. |
| Success and convergence | `.TargetScore(x)` marks a run successful when its best score is at least as good as `x` (with a relative epsilon, default 1e-9) and adds `x` to the stop rule, so iterations to converge are the iterations to reach it. Runs that never succeed count as never converging (infinite), so a p90 that reaches failed runs is reported as ∞ rather than flattering. Without a success criterion, “converge” means the run's own end. |
| Percentiles | Linear interpolation (type 7). Score percentiles are in ascending score order whatever the objective. |
| Sample-size check | Computed from the same Wilson bound the assertion uses, so a trial that passes the check can always pass with zero failures. 95% at 95% confidence needs 73 runs (the spec scenario said “about 59”; corrected). |
| Success-rate bound | `HaveSuccessRate` uses the lower end of the two-sided 95% Wilson interval, which is about a 97.5% one-sided bound. This matches the spec's scenario numbers; switching to a one-sided bound or Clopper–Pearson would be a spec change. |
| Bootstrap | 1,000 resamples from a fixed seed, percentile interval. Assertions use the far end of the interval: `atMost` checks the upper bound, `atLeast` the lower. |
| Baseline comparison | Regressed when the whole interval is worse than baseline minus tolerance; improved when the whole interval is better than the baseline value; otherwise passed. Improvements print a note and appear in `TrialAssertions.BaselineReports`. |
| Missing baseline | Always written to the baselines folder (and to `MOUNTAINEER_ARTIFACT_DIR` if set), then the test fails. An existing baseline is only rewritten when `MOUNTAINEER_UPDATE_BASELINES` matches it, so CI never changes committed baselines. The update report compares the new values with the old file, read before it is overwritten. |
| Metric names and defaults | Names come from the selector's property path (`m => m.Evaluations.P90` → `evaluationsP90`). Direction is inferred only for built-in metrics: higher-is-better for success rate, the trial objective for scores, lower-is-better for iterations, evaluations and durations. Custom metrics must state a direction, or `Track` throws. With no `Track` calls, success rate, median score and median evaluations are tracked. |
| Config hash | SHA-256 of runs, seed source, stop rule and objective, canonical JSON. |
| Environment | `runtime` is `.NET <major>.<minor>`; `os` is a portable `linux-x64` style identifier, so distro-specific runtime identifiers still match. |
| Baseline folder | `baselines/` next to the test project. The project is found from the calling test's source file (`[CallerFilePath]`) when that file exists, otherwise by walking up from the test assembly to the project file. Override with `b.InFolder(...)`, `Baselines.Folder` or `MOUNTAINEER_BASELINE_DIR`. |
| Adapters | `Mountaineer.Testing.Xunit` and `.NUnit` are optional (MAY) and not built in this change. The core package covers parts 1 and 2 on its own; adapters can follow as a separate OpenSpec change. |
| Dogfooding | `dotnet/tests/Mountaineer.QualityTests` uses this package to guard the core algorithms, with committed baselines and a separate `quality` CI job. |
