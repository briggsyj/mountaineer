# Mountaineer.Testing

Statistical trials, confidence-bound quality assertions and regression baselines for [Mountaineer](https://github.com/briggsyj/mountaineer) optimisers. Works with any test framework.

Hill climbers are random, so one passing run proves little. Mountaineer.Testing runs an algorithm many times with fixed seeds, asserts on the results with confidence bounds, and compares them against committed baselines, so a change that quietly makes an algorithm worse fails the build.

## Example

```csharp
using Mountaineer;
using Mountaineer.Testing;

var result = await Trial
    .Of(ctx =>
    {
        var problem = new MyProblem();
        var state = problem.Start();
        return SimulatedAnnealing.Run(ref problem, ref state, options with { Seed = ctx.Seed, Stop = ctx.Stop });
    })
    .Runs(100)
    .StopAfter(iterations: 20_000)
    .TargetScore(0)
    .RunAsync();

result.Should()
    .HaveSuccessRate(atLeast: 0.8)           // asserted on the Wilson lower bound
    .ConvergeWithin(iterations: 5_000)       // p90, seeded bootstrap interval
    .MatchBaseline("my-problem-annealing");  // committed JSON baseline in baselines/
```

Pass `ctx.Seed` and `ctx.Stop` into every run: the trial throws if all runs come back identical, which usually means the seed was ignored. The objective (minimise or maximise) is read from the runs' results.

## Baselines

- Baselines are JSON files in a `baselines/` folder next to the test project. Commit them.
- Create or rewrite them deliberately with `MOUNTAINEER_UPDATE_BASELINES=1` (or a name pattern such as `route-*`). The update report compares the new values with the old ones.
- CI never rewrites baselines. It writes a Markdown summary to `GITHUB_STEP_SUMMARY` and proposed baselines to `MOUNTAINEER_ARTIFACT_DIR`.
- Custom metrics need an explicit direction (`higherIsBetter` or `lowerIsBetter`).

Set trial budgets so that most, but not all, runs succeed (around 80%). A budget every run beats easily hides regressions.

## More

See the [documentation](https://briggsyj.github.io/mountaineer/testing/) for every assertion, setting and outcome.

## Licence

LGPL-3.0-only. See the [repository](https://github.com/briggsyj/mountaineer) for the full specification.
