## MODIFIED Requirements

### Requirement: One algorithm for both APIs

Every algorithm SHALL accept static problems through a zero-size adapter that implements `IProblem<TState>` by forwarding to the static members, so no algorithm is written twice. Static annealing overloads SHALL take the same optional cooling schedule argument and defaults as the instance API.

#### Scenario: Same result from both APIs
- **WHEN** the same problem logic is run once through the static API and once through the instance API with the same options and seed
- **THEN** both runs produce the same result

#### Scenario: Static annealing without a schedule
- **WHEN** a user calls `SimulatedAnnealing.Run<TProblem, TState>(ref state, options)` on a static problem
- **THEN** it runs with the default schedule and an estimated initial temperature
