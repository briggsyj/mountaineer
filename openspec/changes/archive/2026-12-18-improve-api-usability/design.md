# Design: improve API usability

Research behind these decisions: [docs/research/api-design.md](../../../../docs/research/api-design.md).

## Review of v0.1.0

What already matched best practice, and stays:

- Capability interfaces under generic constraints, so a missing capability is a compile error (argmin's model, without its six-slot state type).
- Instance API type inference: `Run(ref problem, ref state, options)` needs no type arguments, which avoids the main usability cost of struct generics.
- Results as data: `SearchResult` with a `StopReason`, never an exception for an exhausted budget (Math.NET and Commons Math throw and lose the best point).
- A documented struct RNG passed by `ref` into user code, so one seed controls everything (scipy's `basinhopping` leaks randomness here; GeneticSharp uses a global).
- Explicit objective direction, carried on the result.
- `Stop` combines rules with OR and reports which rule fired (Timefold, pymoo).

What this change fixes:

| Finding | Evidence | Change |
| --- | --- | --- |
| Annealing needs an absolute start temperature before it runs | simanneal `auto`, Commons Math 4 acceptance probabilities, localsearch adaptive annealer; Timefold's manual setting is a documented pain point | Estimate T0 from sampled moves; schedules become scale-free |
| `AnnealingOptions<TCooling>` forces a factory and `with` | FDG: low barrier to entry, object initialisers for options | Non-generic options; schedule is an optional argument |
| No sensible default schedule | Fixed-steps schedules (simanneal, HeuristicLab) couple cooling to a budget the user already gave | `GeometricCooling.Over(iterations)` when there is an iteration limit |
| Every move is a full evaluation plus a copy | Timefold incremental scoring, HeuristicLab move evaluators, localsearch | `IIncrementalProblem<TState>` and `RunIncremental` |
| Target-only stop can loop forever | argmin and Jenetics default to "never stop" and warn about it | Require a rule that ends the run |
| Negative counts silently become defaults | FDG: validate arguments, throw `ArgumentOutOfRangeException` | Throw |
| `new AdaptiveCooling()` binds to the all-zero struct default | C# rule: parameterless `new S()` never uses optional parameters | Explicit parameterless constructor; built-in schedules throw if default-constructed |

## Decisions

### Scale-free schedules and the estimated start temperature

A schedule now says how the temperature changes relative to where it started. The start temperature is a run option, because it depends on the problem's score scale, not on the schedule. `CoolingStep` carries `Temperature`, `InitialTemperature`, `Iteration` and `AcceptanceRate`; it is a parameter object so fields can be added without breaking user schedules.

When `InitialTemperature` is 0, the run samples `BatchSize` neighbours of the start state before it begins and sets `T0 = −mean(Δ⁺) / ln(p)`, where `Δ⁺` are the worsening deltas and `p` is `InitialAcceptance` (default 0.8, the middle of the 0.8–0.98 range used in the literature and by simanneal). With no worsening move in the sample it uses the mean absolute change, and with no change at all, 1.0. The sample uses the run's `Rng`, so runs stay repeatable; its evaluations count towards `Evaluations` but not `Iterations`. The estimate is start-up work and allocates nothing.

### Default schedule

With an iteration limit, the default is `GeometricCooling.Over(limit, batchSize)`, which ends at 1/1000 of T0. Without one (time limit, no-improvement limit or cancellation only) it is `GeometricCooling(0.995)` per batch. On the Rastrigin sample the defaults reach a better score (3.83) than the previous hand-tuned settings (5.30) with the same seed and budget.

### Delta evaluation

`IIncrementalProblem<TState> : IProblem<TState>` adds `double ProposeMove(in TState, ref Rng)` (returns new − current score and remembers the move) and `void ApplyMove(ref TState)`.

- **Move held by the problem, not a `TMove` type parameter.** A `TMove` type argument cannot be inferred from the call (C# does not infer from constraints), so every call would need four explicit type arguments. Holding the move in the problem, which is already passed by `ref`, keeps inference working. The cost is that a problem instance cannot be shared by concurrent runs, which is already true of any problem with mutable fields.
- **Separate method name.** Generic constraints are not part of a C# signature, so `Run` cannot be overloaded on `IIncrementalProblem`. `RunIncremental` also makes the choice explicit at the call site.
- **Drift control.** Summed deltas drift. The loop re-scores with `Evaluate` once per batch, and before accepting any apparent new best. So the reported best score is always an exact evaluation, and a rounding artefact can never replace the true best. Because of that confirmation, the best is copied eagerly on each confirmed new best rather than lazily.
- **Only annealing for now.** First-improvement hill climbing would benefit in the same way; it is left for a follow-up so this change stays reviewable.

Benchmarks are in the pull request.

### Validation

- `RequireRule` now needs an iteration limit, time limit, no-improvement limit or cancellable token. A target score alone throws, with a message that says why.
- `BatchSize`, `StochasticSamples` and `Restarts` below 0 throw `ArgumentOutOfRangeException`; 0 still means the default.
- `InitialTemperature` must be 0 or positive and finite; `InitialAcceptance` must be 0 or in (0, 1).
- A default-constructed built-in schedule throws `InvalidOperationException` at its first `Next` call (once per batch, so free).

## Considered and not done

- **Delegate-based quick-start façade.** The research's strongest recommendation (a simple façade over the fast core). John declined it: efficiency is the point of the library, so the struct API should be made more accessible instead.
- **US spelling in identifiers** (`Minimize`, `Neighbor`) to match the BCL. Kept British, as AGENTS.md requires; the guidelines do not mandate either.
- **Renaming `SteepestAscent` to `BestImprovement`.** Direction-neutral and pairs with `FirstImprovement`, but "steepest ascent" is the textbook name and the churn is not worth it before users ask.
- **Options as classes.** The guidelines prefer classes for options above 16 bytes, but options here are passed by `in` and created once per run, so the struct costs nothing and keeps `with`.
- **Struct termination combinators** (`Any<T1, T2>`). `Stop` already covers the common rules with no per-iteration cost; custom predicates can come later if asked for.

## Open questions

- Should first-improvement and stochastic hill climbing get incremental variants?
- Should `SearchResult` report the estimated start temperature? It is visible today only through the first `OnBatch` call.
- Should there be a debug mode that checks `ProposeMove` deltas against `Evaluate` (as Timefold's assert modes do)? Mountaineer.Testing could host it.
