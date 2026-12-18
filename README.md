# Mountaineer

A hill-climbing optimisation library for .NET.

> **Status:** early design. There is no code or NuGet package yet. The specs in [`openspec/`](openspec) describe what is planned.

## Packages (planned)

| Package | Purpose |
| --- | --- |
| `Mountaineer` | Hill climbing and simulated annealing, built on struct-based, zero-allocation abstractions. See the [spec](openspec/specs/core/spec.md). |
| `Mountaineer.Testing` | Statistical test runner, quality assertions and regression baselines for stochastic optimisers. See the [spec](openspec/specs/testing/spec.md). |
| `Mountaineer.Testing.Xunit` / `.NUnit` | Optional thin adapters for xUnit and NUnit. |

## Specs

Specs are managed with [OpenSpec](https://github.com/Fission-AI/OpenSpec):

| Path | Contents |
| --- | --- |
| [`openspec/specs/`](openspec/specs) | Agreed behaviour, one folder per capability. Each has a `spec.md` (requirements and scenarios) and a `design.md` (API sketches and open questions). |
| [`openspec/changes/`](openspec/changes) | Proposed changes not yet agreed, such as the deferred [static problem API](openspec/changes/add-static-problem-api/proposal.md). |

## Why Mountaineer.Testing?

Hill climbers are random, so one passing run proves little. `Mountaineer.Testing` runs an algorithm many times with fixed seeds, asserts on the results with confidence bounds, and compares them against committed baselines in CI, so a change that quietly makes an algorithm worse fails the build.

## Contributing

Contributions, ideas and feedback on the specs are welcome. Please read [CONTRIBUTING.md](CONTRIBUTING.md) and the [Code of Conduct](CODE_OF_CONDUCT.md) first. To report a security issue, see [SECURITY.md](SECURITY.md).

## License

Copyright (C) 2026 Mountaineer contributors.

Mountaineer is free software: you can redistribute it and/or modify it under the terms of the [GNU Lesser General Public License, version 3](LICENSE), as published by the Free Software Foundation (SPDX: `LGPL-3.0-only`). The LGPL builds on the [GNU General Public License, version 3](COPYING), which is included as well.

In short: you can use Mountaineer from any application, including closed-source and commercial ones, without that application becoming LGPL. Changes to Mountaineer itself must be shared under the same licence.

This program is distributed in the hope that it will be useful, but WITHOUT ANY WARRANTY; without even the implied warranty of MERCHANTABILITY or FITNESS FOR A PARTICULAR PURPOSE. See the [LICENSE](LICENSE) file for details.
