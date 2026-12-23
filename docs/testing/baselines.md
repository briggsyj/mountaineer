# Baselines

An assertion checks a limit that you chose. A baseline checks that an algorithm is no worse than it was the last time you looked. Mountaineer stores the trial's metrics in a JSON file, which you commit, and compares later runs with it.

```csharp
result.Should().MatchBaseline("distance-annealing");
```

## Create and update

1. Run the test. With no baseline yet, it writes `baselines/distance-annealing.baseline.json` beside the test project and fails, so that a new baseline cannot go unnoticed.
2. Review the file, commit it and run the test again.
3. When you mean to change the algorithm's quality, rewrite the baseline and commit the result:

    ```bash
    MOUNTAINEER_UPDATE_BASELINES=distance-annealing dotnet test
    ```

`MOUNTAINEER_UPDATE_BASELINES` takes names or patterns separated by commas, such as `distance-*`. Set it to `1` or `all` to rewrite every baseline.

## Outcomes

| Outcome | Test | Meaning |
| --- | --- | --- |
| Passed | Passes | Every metric is within its tolerance. |
| Improved | Passes | A metric is clearly better. Consider updating the baseline. |
| Regressed | Fails | A metric's whole confidence interval is worse than the baseline by more than the tolerance. |
| Created | Fails | There was no baseline, so one was written for you to review. |
| Mismatched | Fails | The runs, seeds, stop rule, objective or tracked metrics changed, so a comparison would be unfair. |
| Updated | Passes | You asked for the baseline to be rewritten. |

## Choose what to track

By default a baseline tracks the success rate (within 0.05), the median score (within 5%) and the median evaluations (within 10%). Track your own metrics instead with:

```csharp
result.Should().MatchBaseline("distance-annealing", baseline => baseline
    .Track(m => m.SuccessRate, Tolerance.Absolute(0.03))
    .Track(m => m.Evaluations.P90, Tolerance.Relative(0.1)));
```

Mountaineer knows which direction is better for its own metrics. For a calculated one, pass `direction` and `name` as well.

Metrics based on time are skipped when the operating system or .NET version differs from the baseline's.

## In CI

Leave `MOUNTAINEER_UPDATE_BASELINES` unset in CI, so that only a person can accept a change in quality.

| Variable | Effect |
| --- | --- |
| `GITHUB_STEP_SUMMARY` | A Markdown report is added to this file. GitHub Actions sets it for you. |
| `MOUNTAINEER_REPORT` | A report file to use instead. |
| `MOUNTAINEER_ARTIFACT_DIR` | Proposed new baselines are written here when a check does not match. Upload the folder as an artefact. |
| `MOUNTAINEER_BASELINE_DIR` | Replaces the default `baselines/` folder. |

Run baseline tests on one operating system and .NET version, because floating-point results can differ slightly between platforms.
