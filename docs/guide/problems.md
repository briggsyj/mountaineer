# Defining a problem

A problem is a `struct` that implements `IProblem<TState>`, where the state (a candidate solution) is also a `struct`.

| Member | What it does |
| --- | --- |
| `Evaluate(in state)` | Returns the state's score. |
| `Neighbour(in current, ref candidate, ref rng)` | Overwrites `candidate` with a random neighbour of `current`. |
| `Copy(in source, ref destination)` | Copies one state into another. |

A few rules keep a search correct:

- `Neighbour` must not modify `current`, and must write **all** of `candidate`. The candidate holds leftovers from an earlier move.
- Take every random decision from the `rng` you are given. This is what makes runs [repeatable](repeatability.md).
- A score of `NaN` counts as the worst possible score, so such a state is never accepted as an improvement.

## Minimise or maximise

Lower scores are better by default. Set the objective in the options to change that:

```csharp
var options = new AnnealingOptions
{
    Objective = Objective.Maximise,
    Seed = 42,
    Stop = Stop.After(iterations: 100_000),
};
```

## Small states

A state made only of values can be copied by assignment, as in the [quick start](../getting-started/quick-start.md). For a fixed number of elements, an [inline array](https://learn.microsoft.com/dotnet/csharp/language-reference/builtin-types/struct#inline-arrays) keeps them inside the struct and off the heap. The [Rastrigin sample](https://github.com/briggsyj/mountaineer/blob/main/dotnet/samples/Rastrigin/Program.cs) does this.

## States that own a buffer

A larger state, such as a tour or a bit vector, can own an array. `Copy` must then copy the *contents*, and create the array only when the destination has none:

```csharp
public struct Tour
{
    public int[] Order;
}

public struct TourProblem : IProblem<Tour>
{
    public double[,] Distances;

    public double Evaluate(in Tour state)
    {
        var order = state.Order;
        var length = 0.0;
        for (var i = 0; i < order.Length; i++)
        {
            length += Distances[order[i], order[(i + 1) % order.Length]];
        }

        return length;
    }

    public void Neighbour(in Tour current, ref Tour candidate, ref Rng rng)
    {
        Copy(in current, ref candidate);
        var i = rng.NextInt(candidate.Order.Length);
        var j = rng.NextInt(candidate.Order.Length);
        (candidate.Order[i], candidate.Order[j]) = (candidate.Order[j], candidate.Order[i]);
    }

    public void Copy(in Tour source, ref Tour destination)
    {
        // The destination has no buffer only at start-up, so the search itself never allocates.
        destination.Order ??= new int[source.Order.Length];
        Array.Copy(source.Order, destination.Order, source.Order.Length);
    }
}
```

!!! warning "Do not copy a buffer by assignment"

    `destination = source` copies the reference, not the array. The working states would then share one buffer and the search would corrupt its best state.

## Extra capabilities

Some algorithms need more than a random neighbour. Implement the matching interface to use them:

| Interface | Adds | Used by |
| --- | --- | --- |
| `IEnumerableNeighbourhood<TState>` | `NeighbourCount`, and `Neighbour` by index | Steepest ascent |
| `IRandomisable<TState>` | `Randomise` | Random restart |
| `IIncrementalProblem<TState>` | `ProposeMove` and `ApplyMove` | [Delta evaluation](delta-evaluation.md) |

All three extend `IProblem<TState>`, and a problem can implement any combination. If one is missing, the call does not compile, so you never find out at run time.
