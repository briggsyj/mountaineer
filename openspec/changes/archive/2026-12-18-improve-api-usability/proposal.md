# Proposal

## Why

A usability review of the v0.1.0 API, backed by research into the .NET Framework Design Guidelines and comparable optimisation libraries ([research report](../../../../docs/research/api-design.md)), found four problems with the struct API:

1. **Simulated annealing needs two magic numbers before it does anything.** Every cooling schedule's constructor takes an absolute initial temperature, which depends on the scale of the user's scores. Choosing it is the most common simulated-annealing usability failure in the libraries surveyed; simanneal, Commons Math 4 and localsearch all automate it.
2. **The schedule type leaks into the options type.** `AnnealingOptions<TCooling>` is generic, so creating options needs `AnnealingOptions.Create(new GeometricCooling(...)) with { ... }` instead of an object initialiser, and code that stores options has to name the schedule type.
3. **Every move re-scores the whole state.** Delta evaluation (score the change, apply only if accepted) is the biggest performance lever in local search (Timefold, HeuristicLab, localsearch, simanneal), and the library had no way to use it. The 2× speed target was missed partly because the full-evaluation loop has no headroom.
4. **Some invalid options silently misbehave.** A target score alone can loop forever; negative batch sizes, sample counts and restart counts silently became defaults.

John decided (2026-12-18) to stay strictly struct-only, with no delegate-based façade, and to make the struct API more accessible instead. This change does that without touching the hot-path rules.

## What Changes

- **BREAKING:** cooling schedules describe the shape of the cooling only. `GeometricCooling(alpha)`, `LinearCooling(decrement, minimum)` (shares of the initial temperature), `LogarithmicCooling(rate)` and `AdaptiveCooling(targetAcceptance, gain, targetDecay, minimum, maximum)` (bounds relative to the initial temperature) lose their `initial` parameter. `ICoolingSchedule` loses `InitialTemperature`, and `Next` takes a `CoolingStep` parameter object.
- **BREAKING:** `AnnealingOptions` is no longer generic. The schedule is an optional argument to `SimulatedAnnealing.Run`, and `AnnealingOptions.Create` is removed.
- New `AnnealingOptions.InitialTemperature` (0 estimates it from a sample of moves) and `InitialAcceptance` (default 0.8).
- New default schedule when none is passed: `GeometricCooling.Over` the iteration limit (to 1/1000 of the start temperature), or `GeometricCooling(0.995)` without one.
- New `IIncrementalProblem<TState>` capability and `SimulatedAnnealing.RunIncremental` for delta evaluation.
- A target score is no longer accepted as the only stopping rule; negative numeric options throw; a default-constructed built-in schedule throws instead of freezing the search.

## Capabilities

### New Capabilities

None.

### Modified Capabilities

- `core`: simulated annealing, cooling schedules, configuration, stopping rules, problem contract.
- `static-problem-api`: static annealing overloads follow the new argument order and default schedule.

## Impact

- Breaking changes to the annealing API before the first NuGet release, so no deprecation path is needed.
- Hill-climbing signatures are unchanged.
- No change to the struct-only, zero-allocation and compile-time-capability rules. New tests cover zero allocation and repeatability for the incremental loop.
- Quality baselines are unchanged: tests that set an explicit temperature follow exactly the same trajectory as before.
