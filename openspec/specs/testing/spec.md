# testing Specification

## Purpose

`Mountaineer.Testing` is a companion NuGet package for writing unit tests about how well a stochastic optimiser performs: a statistical runner with quality assertions, and regression baselines checked in CI. Status: implemented in `dotnet/src/Mountaineer.Testing`, except the optional xUnit and NUnit adapters. Benchmark problem suites are out of scope. Design detail, API sketches and open questions are in [design.md](design.md).

## Requirements

### Requirement: Repeatable trials

The runner SHALL execute one algorithm on one problem N times, each run with its own seed, and return a `TrialResult` holding per-run records and summary metrics. The same seeds SHALL produce the same numbers on any machine.

#### Scenario: Rerunning a trial
- **WHEN** a trial is run twice with the same factory, problem, N, seeds and stop rule
- **THEN** both `TrialResult`s contain identical per-run scores, iterations and evaluations

### Requirement: Seed sources

The runner SHALL support sequential, fixed-list and random seed sources. Fixed seeds SHALL be the default, and random seeds SHALL be printed on failure so runs can be replayed.

#### Scenario: Random seeds fail
- **WHEN** a trial using random seeds fails an assertion
- **THEN** the failure message lists the seeds used

### Requirement: Parallel execution

Runs SHALL execute in parallel by default. Each run SHALL own its RNG, and results SHALL be sorted by seed before aggregation.

#### Scenario: Different completion order
- **WHEN** parallel runs finish in a different order between two trials
- **THEN** the aggregated metrics are identical

### Requirement: Trial metrics

A `TrialResult` SHALL report success rate, best score, median score, p10 and p90 scores, median and p90 iterations and time to converge, and evaluations. Each `RunRecord` SHALL hold seed, best score, iterations, evaluations, duration and success flag.

#### Scenario: Summary after a trial
- **WHEN** a 100-run trial completes
- **THEN** the result exposes every listed metric and 100 run records

### Requirement: Framework-agnostic assertions

Quality assertions SHALL be a fluent `Should()` chain on `TrialResult` that throws on failure, so it works in any test framework.

#### Scenario: Failing assertion
- **WHEN** an assertion's condition is not met
- **THEN** it throws an exception

### Requirement: Informative failure messages

A failed assertion SHALL state the expected value, the observed value, the confidence bound used and the failing seeds. Rerunning one failing seed SHALL reproduce that run exactly.

#### Scenario: Success rate too low
- **WHEN** a trial asserting at least 95% success observes 91 of 100 runs succeeding
- **THEN** the message gives the expected rate, the observed count, the confidence lower bound and the failing seeds

### Requirement: Confidence-bound assertions

Success rate SHALL be asserted on the lower bound of a 95% Wilson score interval. Medians and percentiles SHALL be asserted on a seeded bootstrap confidence interval (1,000 resamples). The confidence level SHALL be configurable per assertion.

#### Scenario: Observed rate above threshold but not proven
- **WHEN** the observed success rate meets the threshold but the Wilson lower bound does not
- **THEN** the assertion fails

### Requirement: Sample size check

If N is too small for an assertion to be provable at the chosen confidence, the runner SHALL fail fast with a message giving the number of runs needed.

#### Scenario: Too few runs
- **WHEN** a trial of 20 runs asserts at least 95% success at 95% confidence
- **THEN** it fails before asserting, with a message that 73 runs with zero failures are needed

### Requirement: Machine-independent cost by default

Wall-clock time SHALL be reported but not asserted by default. Iterations and evaluations SHALL be the default cost metrics. Score comparisons SHALL use a small epsilon.

#### Scenario: Default assertions on a slow machine
- **WHEN** a trial runs on a slower machine with the default assertions
- **THEN** the outcome does not change because of elapsed time

### Requirement: Baseline matching

`MatchBaseline(name)` SHALL compare a trial's tracked metrics against a committed JSON baseline using per-metric absolute or relative tolerances and a direction. The outcome SHALL be pass, regressed (fail) or improved (pass, with a note to update the baseline).

#### Scenario: Metric improved
- **WHEN** a tracked metric is better than the baseline in its stated direction
- **THEN** the check passes and suggests updating the baseline

#### Scenario: Metric regressed
- **WHEN** the whole confidence interval of a tracked metric is worse than the baseline value minus tolerance
- **THEN** the check fails as regressed

#### Scenario: Noise within the interval
- **WHEN** a metric moves but its confidence interval still overlaps the tolerated range
- **THEN** the check does not fail

### Requirement: Missing baseline

When no baseline file exists, the check SHALL record one and fail with "Baseline created; review and commit it".

#### Scenario: First run in CI
- **WHEN** `MatchBaseline` runs and the baseline file is missing
- **THEN** a baseline file is written and the test fails

### Requirement: Baseline file format

Baselines SHALL be stored by default at `baselines/<name>.baseline.json` next to the test project, in a configurable folder. Each file SHALL record a schema version, name, creation time, environment, trial settings with a config hash, and tracked metrics with tolerance and direction.

#### Scenario: Trial settings changed
- **WHEN** N, seeds or the stop rule differ from those behind the baseline's config hash
- **THEN** the check reports that the baseline no longer matches instead of comparing

#### Scenario: Different environment
- **WHEN** the OS or runtime differs from the baseline's environment
- **THEN** time-based metrics are skipped

### Requirement: Deliberate baseline updates

Baselines SHALL be rewritten only when `MOUNTAINEER_UPDATE_BASELINES` is set (all, or names matching a pattern such as `route-*`). CI SHALL never write baselines automatically.

#### Scenario: Selective local update
- **WHEN** tests run with `MOUNTAINEER_UPDATE_BASELINES=route-*`
- **THEN** only baselines whose names match `route-*` are rewritten

### Requirement: CI reporting

The package SHALL write a Markdown summary to `GITHUB_STEP_SUMMARY` when set (or `MOUNTAINEER_REPORT` if set) and proposed baselines to `MOUNTAINEER_ARTIFACT_DIR`. It SHALL have no dependency on a specific CI system.

#### Scenario: Running in GitHub Actions
- **WHEN** quality tests run with `GITHUB_STEP_SUMMARY` and `MOUNTAINEER_ARTIFACT_DIR` set
- **THEN** a table of metric, baseline, current, change and result is written to the summary, and proposed baselines to the artefact folder

### Requirement: Optional test framework adapters

Optional packages `Mountaineer.Testing.Xunit` and `Mountaineer.Testing.NUnit` MAY provide a `[Trial]` attribute, native assertion exceptions, test output logging, automatic `Category=Quality` tagging and baseline names taken from the test. The core package SHALL work without them.

#### Scenario: Baseline name from the test
- **WHEN** an adapter-based test calls `MatchBaseline()` without a name
- **THEN** the baseline is named from the test's class and method
