# Specs and roadmap

Mountaineer's behaviour is agreed in written specs before it is built, using [OpenSpec](https://github.com/Fission-AI/OpenSpec). They live in the repository, beside the code.

| Spec | Covers |
| --- | --- |
| [Core](https://github.com/briggsyj/mountaineer/blob/main/openspec/specs/core/spec.md) | Problems, algorithms, cooling, stop rules, observers and performance. |
| [Static problem API](https://github.com/briggsyj/mountaineer/blob/main/openspec/specs/static-problem-api/spec.md) | Problems defined as types. |
| [Testing](https://github.com/briggsyj/mountaineer/blob/main/openspec/specs/testing/spec.md) | Trials, assertions and baselines. |

Each has a `design.md` beside it with the reasoning and any open questions.

## What is next

Proposed changes are in [`openspec/changes/`](https://github.com/briggsyj/mountaineer/tree/main/openspec/changes). The largest is a [Rust port](https://github.com/briggsyj/mountaineer/blob/main/openspec/changes/add-rust-port/proposal.md) that must meet the same specs and quality baselines as the .NET library.

To suggest a change, open an [issue](https://github.com/briggsyj/mountaineer/issues) or read [CONTRIBUTING.md](https://github.com/briggsyj/mountaineer/blob/main/CONTRIBUTING.md#specs).
