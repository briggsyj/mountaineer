# Delta evaluation

Many moves change only a small part of a state. Swapping two cities in a tour of 1,000 affects a handful of distances, yet `Evaluate` adds up all 1,000. Delta evaluation scores only what changed, and a rejected move costs no copy at all.

On the 60-city [travelling salesman sample](https://github.com/briggsyj/mountaineer/blob/main/dotnet/samples/TravellingSalesman/Program.cs) it is about five times faster than full evaluation. The gain grows with the size of the state.

## Implement it

`IIncrementalProblem<TState>` adds two members to `IProblem<TState>`:

- `ProposeMove` picks a random move, **remembers it in the problem**, and returns the new score minus the current one.
- `ApplyMove` applies the remembered move. It is called only if the move is accepted.

This problem looks for a subset of numbers whose sum is as close to a target as possible. Flipping one number in or out changes the sum by that number alone, so a move is scored without adding everything up again:

```csharp
public struct Subset
{
    public bool[] Chosen;
    public double Sum;
}

public struct SubsetSum : IIncrementalProblem<Subset>
{
    public double[] Numbers;
    public double Target;
    private int _move;

    public double ProposeMove(in Subset current, ref Rng rng)
    {
        _move = rng.NextInt(Numbers.Length);
        return Math.Abs(SumAfterFlip(in current, _move) - Target) - Math.Abs(current.Sum - Target);
    }

    public void ApplyMove(ref Subset state)
    {
        state.Sum = SumAfterFlip(in state, _move);
        state.Chosen[_move] = !state.Chosen[_move];
    }

    // Scores from the numbers themselves, so rounding errors in Sum cannot build up in the result.
    public double Evaluate(in Subset state)
    {
        var sum = 0.0;
        for (var i = 0; i < Numbers.Length; i++)
        {
            sum += state.Chosen[i] ? Numbers[i] : 0.0;
        }

        return Math.Abs(sum - Target);
    }

    public void Neighbour(in Subset current, ref Subset candidate, ref Rng rng)
    {
        Copy(in current, ref candidate);
        var i = rng.NextInt(Numbers.Length);
        candidate.Sum = SumAfterFlip(in current, i);
        candidate.Chosen[i] = !candidate.Chosen[i];
    }

    public void Copy(in Subset source, ref Subset destination)
    {
        destination.Chosen ??= new bool[source.Chosen.Length];
        Array.Copy(source.Chosen, destination.Chosen, source.Chosen.Length);
        destination.Sum = source.Sum;
    }

    private readonly double SumAfterFlip(in Subset state, int i) =>
        state.Chosen[i] ? state.Sum - Numbers[i] : state.Sum + Numbers[i];
}
```

## Run it

```csharp
var problem = new SubsetSum { Numbers = [31.5, 12.25, 8, 44.75, 19, 27.5, 3.25], Target = 75 };
var subset = new Subset { Chosen = new bool[problem.Numbers.Length] };

var result = SimulatedAnnealing.RunIncremental(ref problem, ref subset, new AnnealingOptions
{
    Seed = 42,
    Stop = Stop.After(iterations: 100_000, targetScore: 0),
});
```

`RunIncremental` takes the same options, cooling schedules and observers as `Run`.

## Rounding

Adding up thousands of small changes lets floating-point error creep in. Mountaineer re-scores the current state with `Evaluate` once per batch and whenever a new best appears, so the best score it reports is always exact. These calls count towards `Evaluations`.

!!! tip "Test your delta"

    A wrong delta does not crash; it quietly steers the search the wrong way. Add a test that applies random moves and checks each delta against the difference between two calls to `Evaluate`.
