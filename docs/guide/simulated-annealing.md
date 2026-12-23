# Simulated annealing

Simulated annealing always accepts a move that is better or equal, and sometimes accepts a worse one. That lets it climb out of local optima. A move that is worse by Δ is accepted with probability `exp(−Δ / T)`, where the temperature `T` falls as the run goes on.

## Use the defaults

A seed and a stop rule are enough:

```csharp
var options = new AnnealingOptions
{
    Seed = 42,
    Stop = Stop.After(iterations: 1_000_000),
};

var result = SimulatedAnnealing.Run(ref problem, ref state, options);
```

By default:

- The **starting temperature** is estimated by sampling neighbours of the starting state, so that a typical worsening move is accepted 80% of the time. The samples count towards `Evaluations`, but not `Iterations`.
- The **cooling** is geometric, falling to a thousandth of the starting temperature over the iteration limit. With no iteration limit, the temperature is multiplied by 0.995 after each batch.

!!! tip

    Set an iteration limit even if you also set a time limit. It is what lets the default schedule spread cooling over the whole run.

## Set the temperature

| Option | Default | Meaning |
| --- | --- | --- |
| `InitialTemperature` | Estimated | The starting temperature. Setting it skips the estimate. |
| `InitialAcceptance` | 0.8 | The share of worsening moves to accept at the start, when estimating. |
| `BatchSize` | 100 | Iterations between temperature updates. |

Lower `InitialAcceptance` when the starting state is already good and you want to refine it, rather than explore.

## Choose a cooling schedule

Pass a schedule as an argument before the options:

```csharp
SimulatedAnnealing.Run(ref problem, ref state, new AdaptiveCooling(targetAcceptance: 0.3), options);
```

| Schedule | After each batch | Good for |
| --- | --- | --- |
| `GeometricCooling(alpha)` | Multiplies the temperature by `alpha`. | A sound default. `GeometricCooling.Over(iterations)` works out `alpha` for you. |
| `LinearCooling(decrement, minimum)` | Subtracts a fixed share of the starting temperature. | Short runs with a known length. |
| `LogarithmicCooling(rate)` | Cools slowly, by the logarithm of the iteration. | Rugged landscapes and long runs. |
| `AdaptiveCooling(targetAcceptance, …)` | Steers towards a target acceptance rate. | Problems whose score scale changes during the search. |

Schedules describe the *shape* of the cooling relative to the starting temperature, so one schedule works whatever the scale of your scores.

## Write your own schedule

Implement `ICoolingSchedule` on a struct. It may hold mutable state, because each run works on its own copy.

```csharp
/// <summary>Cools geometrically, but reheats when almost nothing is accepted.</summary>
public struct ReheatingCooling : ICoolingSchedule
{
    public double Next(in CoolingStep step) =>
        step.AcceptanceRate < 0.01
            ? step.InitialTemperature * 0.1
            : step.Temperature * 0.99;
}
```

`CoolingStep` carries the current and starting temperatures, the iteration count and the acceptance rate of the batch just finished.
