# Assertions

`result.Should()` starts a chain of checks. Each compares your limit with a **confidence bound**, not with the raw figure, so a small or lucky sample cannot pass by chance. A failure throws a `TrialAssertionException` that lists the seeds that failed.

```csharp
result.Should()
    .HaveSuccessRate(atLeast: 0.9)
    .HaveMedianScore(atMost: 0.05)
    .HaveScorePercentile(90, atMost: 0.5)
    .ConvergeWithin(iterations: 5_000)
    .HaveEvaluations(atMost: 10_000);
```

| Assertion | Checks |
| --- | --- |
| `HaveSuccessRate` | The share of successful runs. Needs `TargetScore` or `SuccessWhen` on the trial. |
| `HaveMedianScore`, `HaveScorePercentile` | The best scores, against `atMost`, `atLeast` or both. |
| `ConvergeWithin` | Iterations needed to succeed, at the 90th percentile by default. A run that never succeeds counts as infinite. |
| `HaveEvaluations` | Evaluations per run, at the median by default. |
| `ConvergeWithinTime` | Wall-clock time to succeed. It depends on the machine, so prefer `ConvergeWithin`. |
| `MatchBaseline` | The committed [baseline](baselines.md). |

Success rates use the Wilson score interval. The rest use a seeded bootstrap interval, so they are repeatable too. Confidence is 95% unless you pass `confidence`.

## How many runs do I need?

Proving a high success rate takes a surprising number of runs, even when none fail:

| Success rate to prove | Runs needed with no failures |
| --- | --- |
| 80% | 16 |
| 90% | 35 |
| 95% | 73 |
| 99% | 381 |

If a trial is too small to prove the rate you ask for, `HaveSuccessRate` fails and tells you how many runs it needs. No number of runs can prove 100%.
