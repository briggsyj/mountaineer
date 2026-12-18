# Tasks

Deferred until after v1. Resolve the open questions in [design.md](design.md) before starting.

## 1. Decide

- [ ] 1.1 Decide whether the static API is worth shipping if most real problems carry data
- [ ] 1.2 Benchmark the adapter approach against dedicated static overloads

## 2. Build

- [ ] 2.1 Add the three static problem interfaces
- [ ] 2.2 Add the zero-size forwarding adapter
- [ ] 2.3 Add static-problem overloads for every algorithm

## 3. Verify

- [ ] 3.1 Zero-allocation tests for static runs
- [ ] 3.2 Tests that static and instance APIs give identical results for the same seed
- [ ] 3.3 Sample and docs, including guidance on when to use the instance API
