# Hill climbing

Hill climbing moves to better neighbours until it is told to stop or gets stuck. It is quick and has little to tune, but it stops at the first local optimum it cannot climb out of.

| `HillClimbing` method | Each iteration | Problem implements |
| --- | --- | --- |
| `FirstImprovement` | Tries one random neighbour and moves if it is better. | `IProblem<TState>` |
| `Stochastic` | Samples several neighbours and picks one of the better ones, favouring bigger gains. | `IProblem<TState>` |
| `SteepestAscent` | Scores every neighbour and moves to the best. | `IEnumerableNeighbourhood<TState>` |
| `RandomRestart` | First-improvement climbs from random starts. | `IRandomisable<TState>` |
| `RandomRestartSteepestAscent` | Steepest-ascent climbs from random starts. | Both of the above |

"Ascent" is the usual name, but every method follows the [objective](problems.md#minimise-or-maximise) you set, which is to minimise by default.

## First improvement and stochastic

Both need at least one [stop rule](stopping.md) that ends the run:

```csharp
var options = new ClimbOptions
{
    Seed = 42,
    Stop = Stop.After(iterations: 100_000, noImprovement: 5_000),
};

HillClimbing.FirstImprovement(ref problem, ref state, options);
HillClimbing.Stochastic(ref problem, ref state, options with { StochasticSamples = 16 });
```

`StochasticSamples` defaults to 8.

## Steepest ascent

Steepest ascent is deterministic and ends by itself at a local optimum, with `StopReason.LocalOptimum`. Stop rules are optional:

```csharp
var result = HillClimbing.SteepestAscent(ref problem, ref state, new ClimbOptions());
```

Each iteration costs one evaluation per neighbour, so it suits small neighbourhoods. It also makes a good final polish after simulated annealing.

## Random restart

Random restart runs several climbs from random starts and keeps the best result:

```csharp
var restarted = HillClimbing.RandomRestart(ref problem, ref state, new RestartOptions
{
    Seed = 42,
    Restarts = 20,
    RestartStop = Stop.After(iterations: 10_000, noImprovement: 1_000),
    Stop = Stop.After(time: TimeSpan.FromSeconds(5)),
});
```

- `Restarts` is the number of climbs. It defaults to 10.
- `RestartStop` limits each climb. It is required for `RandomRestart`, and optional for `RandomRestartSteepestAscent`.
- `Stop` limits the run as a whole, and is optional.
- The starting `state` is used only as a template for storage, so a state that owns a buffer must arrive with one of the right size.
