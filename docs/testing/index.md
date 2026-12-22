# Running trials

A stochastic optimiser can pass a test by luck and fail it by bad luck. `Mountaineer.Testing` runs an algorithm many times with fixed seeds, then asserts on the results as a group. It works with any test framework.

```csharp
using Mountaineer;
using Mountaineer.Testing;

var result = await Trial
    .Of(ctx =>
    {
        var problem = new Distance();
        var state = 0;
        var options = new AnnealingOptions { Seed = ctx.Seed, Stop = ctx.Stop };
        return SimulatedAnnealing.Run(ref problem, ref state, options);
    })
    .Runs(100)
    .StopAfter(iterations: 20_000)
    .TargetScore(0)
    .RunAsync();

result.Should()
    .HaveSuccessRate(atLeast: 0.95)
    .ConvergeWithin(iterations: 5_000)
    .MatchBaseline("distance-annealing");
```

Pass `ctx.Seed` and `ctx.Stop` into every run. If all runs come back identical, the trial throws, because that usually means the seed was ignored. Call `AllowIdenticalRuns()` when the algorithm really is deterministic.

!!! warning "Build the problem inside the function"

    Runs execute in parallel, so each needs its own problem and state variables.

## Configure a trial

| Method | Default | Purpose |
| --- | --- | --- |
| `Runs(n)` | 100 | The number of runs. |
| `Seeds(source)` | 1, 2, 3, … | Where seeds come from. |
| `StopAfter(…)`, `Stop(stop)` | None | The stop rule given to each run. |
| `TargetScore(score)` | None | A run succeeds if it reaches this score. It also stops the run. |
| `SuccessWhen(run => …)` | None | A custom definition of success. |
| `Objective(objective)` | Read from the runs | Fails the trial if a run went in the other direction. |
| `Parallelism(n)` | Processor count | The number of runs at once. |
| `Named(name)` | None | The default [baseline](baselines.md) name. |

Seeds are sequential by default, so a trial gives the same answer every time. `SeedSource.Fixed(…)` runs a list of your own, and `SeedSource.Random()` explores fresh seeds. A failed trial with random seeds prints them all, so you can replay it.

## Choose a useful budget

Set the budget so that most runs succeed, but not all: about 80% is a good aim. If every run succeeds easily, an algorithm can get a good deal worse before the test notices.

## Explore the results

`TrialResult` has a record of every run, along with summaries:

```csharp
Console.WriteLine($"{result.Successes}/{result.Runs} succeeded");
Console.WriteLine($"Median score {result.MedianScore}, p90 evaluations {result.Evaluations.P90}");

foreach (var run in result.Records)
{
    Console.WriteLine($"Seed {run.Seed}: {run.BestScore} after {run.Iterations} iterations");
}
```

Next: [assertions](assertions.md) and [baselines](baselines.md).
