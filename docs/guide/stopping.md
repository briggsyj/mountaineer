# Stopping and results

## Stop rules

`Stop` combines any number of rules. The first one met ends the run.

```csharp
var stop = Stop.After(iterations: 1_000_000, targetScore: 0)
    .OrAfter(TimeSpan.FromSeconds(5))
    .OrNoImprovementFor(50_000)
    .OrWhen(cancellationToken);
```

| Rule | `Stop.After` argument | `StopReason` |
| --- | --- | --- |
| Iteration limit | `iterations` | `MaxIterations` |
| Time limit | `time` | `TimeLimit` |
| Target score reached | `targetScore` | `TargetScore` |
| No improvement for a number of iterations | `noImprovement` | `NoImprovement` |
| Cancellation | `cancellationToken` | `Cancelled` |

- A target score is not enough by itself, because the search may never reach it. Add another rule, or the run throws an `ArgumentException`.
- The clock and the cancellation token are checked every 256 evaluations, so a run may overshoot by up to 255.
- Time limits make results depend on the speed of the machine. Use iterations when runs must be [repeatable](repeatability.md).
- Cancelling does not throw. The run returns normally with the best state found so far.

Two more reasons come from the algorithms: `LocalOptimum` from steepest ascent, and `RestartsCompleted` from random restart.

## Results

The best state is written to the state variable you passed by `ref`. The returned `SearchResult` holds everything else:

| Property | Meaning |
| --- | --- |
| `BestScore` | The score of the best state. |
| `Iterations` | Iterations run, across all restarts. |
| `Evaluations` | Candidates scored, across all restarts. |
| `Elapsed` | Wall-clock time. |
| `StopReason` | The rule that ended the run. |
| `RestartsCompleted` | Climbs finished (random restart only). |
| `Objective` | Whether the run minimised or maximised. |

`Evaluations` is the fairest way to compare the cost of algorithms, because an iteration of steepest ascent scores a whole neighbourhood.
