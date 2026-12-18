# Proposal

## Why

Many problems, such as Rastrigin, carry no data of their own: everything lives in the state. Defining them as instances adds a `ref TProblem` parameter to every call for no benefit. C# static abstract interface members let a problem be a type instead, so there is nothing to construct and the JIT can call every member directly.

**Status:** deferred, planned for after v1. This change stays open until it is scheduled.

## What Changes

- Add an optional, instance-free way to define problems using static abstract interface members (`IStaticProblem<TState>` and its enumerable and randomisable variants).
- Algorithms accept static problems through explicit generic arguments, served by a zero-size adapter so each algorithm is written once.
- The instance-based `IProblem<TState>` stays the primary API. Nothing in the `core` capability changes.

## Capabilities

### New Capabilities

- `static-problem-api`: defining problems as types with static abstract members, and running every algorithm against them.

### Modified Capabilities

None.

## Impact

- New public interfaces and generic overloads in the `Mountaineer` package.
- Same targets (.NET 8 and .NET 10) and the same guarantees as the core: value types only, zero allocation per iteration, compile-time capability checks.
- Open questions on whether this is worth shipping are in [design.md](design.md).
