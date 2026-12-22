# Performance

## Why everything is a struct

.NET compiles a separate copy of a generic method for each struct type argument. Because problems, states, schedules and observers are all structs, the JIT sees the exact code each run needs and can inline your `Evaluate` and `Neighbour` into the search loop. There are no delegates, interface dispatch or boxing in the way.

After start-up, a run allocates nothing, whatever its length. Tests check this for every algorithm.

## Get the most from it

1. **Make `Evaluate` cheap.** It usually dominates the run time. If moves are small, [delta evaluation](delta-evaluation.md) is the biggest win available.
2. **Do not allocate in your problem.** Mountaineer cannot remove allocations made in `Evaluate`, `Neighbour` or an observer. Avoid LINQ, lambdas that capture variables, and new arrays.
3. **Keep small states in the struct.** Use fields or an inline array. For larger states, own a buffer and [reuse it in `Copy`](problems.md#states-that-own-a-buffer).
4. **Mark members `readonly`** where they do not change the struct. This avoids hidden defensive copies.
5. **Measure in Release.** Debug builds disable the inlining that the design relies on.

## Benchmarks

The repository has a [BenchmarkDotNet](https://benchmarkdotnet.org/) suite that compares Mountaineer with a conventional implementation built on delegates and `System.Random`. From `dotnet/`:

```bash
dotnet run -c Release --project benchmarks/Mountaineer.Benchmarks -- --filter '*'
```

When the score itself is expensive, both spend nearly all their time in it, so expect a modest gain from the struct design alone and a larger one from delta evaluation. The [v0.1.0 release notes](https://github.com/briggsyj/mountaineer/releases/tag/v0.1.0) list the figures measured for that release.
