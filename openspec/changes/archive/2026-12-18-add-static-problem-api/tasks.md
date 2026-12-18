# Tasks

Brought forward from "after v1": implemented together with the core (December 2026).

## 1. Decide

- [x] 1.1 Decide whether the static API is worth shipping if most real problems carry data
- [x] 1.2 Benchmark the adapter approach against dedicated static overloads

## 2. Build

- [x] 2.1 Add the three static problem interfaces
- [x] 2.2 Add the zero-size forwarding adapter
- [x] 2.3 Add static-problem overloads for every algorithm

## 3. Verify

- [x] 3.1 Zero-allocation tests for static runs
- [x] 3.2 Tests that static and instance APIs give identical results for the same seed
- [x] 3.3 Sample and docs, including guidance on when to use the instance API
