# Tasks

## 1. Cooling and options

- [x] 1.1 Make schedules scale-free and pass `CoolingStep` to `Next`
- [x] 1.2 Make `AnnealingOptions` non-generic, with `InitialTemperature` and `InitialAcceptance`
- [x] 1.3 Pass the schedule as an optional argument; add the budget-aware default (`GeometricCooling.Over`)
- [x] 1.4 Estimate the initial temperature from a sample of moves when it is 0
- [x] 1.5 Throw from built-in schedules that were default-constructed; give `AdaptiveCooling` an explicit parameterless constructor

## 2. Delta evaluation

- [x] 2.1 Add `IIncrementalProblem<TState>`
- [x] 2.2 Add `SimulatedAnnealing.RunIncremental` with per-batch and new-best re-scoring
- [x] 2.3 Implement it in the travelling-salesman sample and benchmark it against full evaluation

## 3. Validation

- [x] 3.1 Reject a target score as the only stopping rule
- [x] 3.2 Reject negative batch sizes, sample counts and restart counts

## 4. Verify and document

- [x] 4.1 Tests: estimate, default schedule, incremental equivalence and exactness, allocation, validation, compile-time capability
- [x] 4.2 Update the README, samples, static API and specs
- [x] 4.3 Add the research report under `docs/research/`
