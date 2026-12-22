# Observing progress

An observer receives progress during a run. Implement `ISearchObserver<TState>` on a struct and pass it by `ref`; anything it records is in your variable afterwards.

```csharp
public struct ProgressLog : ISearchObserver<int>
{
    public int Improvements;

    // Called whenever the best score improves.
    public void OnImproved(in int best, double score, long iteration) => Improvements++;

    // Called after each batch of iterations.
    public void OnBatch(in SearchProgress progress)
    {
        if (progress.Iteration % 10_000 == 0)
        {
            Console.WriteLine($"{progress.Iteration:N0}: best {progress.BestScore:G4}, T = {progress.Temperature:G3}");
        }
    }
}
```

```csharp
var log = new ProgressLog();
SimulatedAnnealing.Run(ref problem, ref state, options, ref log);
Console.WriteLine($"Improved {log.Improvements} times");
```

- `SearchProgress` also carries the evaluations, acceptance rate, current score and elapsed time. `Temperature` is `NaN` for hill climbing.
- `BatchSize` in the options sets how often `OnBatch` is called: every 100 iterations by default for annealing, and every 1,000 for hill climbing. For annealing it also sets how often the temperature changes.
- `best` is a working state. To keep it after `OnImproved` returns, copy its contents.
- Observers run inside the search loop, so anything they allocate counts against you. With no observer, the JIT removes the calls entirely.
