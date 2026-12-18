# Static abstract problem API design

_Draft, 18 December 2026. Deferred: not part of v1._

Why this change exists is in [proposal.md](proposal.md) and the requirements it adds are in [specs/static-problem-api/spec.md](specs/static-problem-api/spec.md). This document holds the contracts, API sketch, trade-offs and open questions.

## Overview

An optional second way to define a problem in [Mountaineer core](../../specs/core/design.md), using C# static abstract interface members. The problem is a type, not an instance, so there is nothing to construct or pass around, and the JIT can call every member directly.

**Status:** spec only, planned for after v1. The instance-based `IProblem<TState>` stays the primary API.

## Why

- Problems that carry no data of their own (such as Rastrigin, where everything lives in the state) don't need an instance at all.
- Removes the `ref TProblem` parameter from every call.
- Makes "no hidden heap state" even more explicit.

## Contracts

```csharp
public interface IStaticProblem<TState> where TState : struct
{
    static abstract double Evaluate(in TState state);
    static abstract void Neighbour(in TState current, ref TState candidate, ref Rng rng);
    static abstract void Copy(in TState source, ref TState destination);
}

public interface IStaticEnumerableNeighbourhood<TState> : IStaticProblem<TState> where TState : struct
{
    static abstract int NeighbourCount(in TState current);
    static abstract void Neighbour(in TState current, int index, ref TState candidate);
}

public interface IStaticRandomisable<TState> : IStaticProblem<TState> where TState : struct
{
    static abstract void Randomise(ref TState state, ref Rng rng);
}
```

## API sketch

```csharp
var best = default(RastriginState);
SearchResult result = SimulatedAnnealing.Run<Rastrigin, RastriginState, GeometricCooling>(ref best, options);
```

Internally, a zero-size adapter struct implements `IProblem<TState>` by forwarding to the static members, so every algorithm is written once and serves both APIs.

## Requirements

- Supported on all core target frameworks (.NET 8 and .NET 10).
- Same guarantees as the core: value types only, zero allocation per iteration, compile-time capability checks.

## Trade-offs

- Problem data (such as a distance matrix) must live in the state or in static fields. Static fields make concurrent runs with different data unsafe, so problems with data should keep using the instance API.
- Explicit generic arguments are often needed, since nothing can be inferred from a problem instance.

## Open questions

- [ ] Is the adapter approach fast enough, or do algorithms need dedicated static overloads?
- [ ] Is this worth shipping at all if most real problems carry data?
