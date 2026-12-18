# Mountaineer

A hill-climbing optimisation library for .NET.

> **Status:** early design. There is no code or NuGet package yet. The specs in [`docs/specs`](docs/specs) describe what is planned.

## Packages (planned)

| Package | Purpose |
| --- | --- |
| `Mountaineer` | Hill climbing and simulated annealing, built on struct-based, zero-allocation abstractions. See the [spec](docs/specs/mountaineer-core.md). |
| `Mountaineer.Testing` | Statistical test runner, quality assertions and regression baselines for stochastic optimisers. See the [spec](docs/specs/mountaineer-testing.md). |
| `Mountaineer.Testing.Xunit` / `.NUnit` | Optional thin adapters for xUnit and NUnit. |

## Why Mountaineer.Testing?

Hill climbers are random, so one passing run proves little. `Mountaineer.Testing` runs an algorithm many times with fixed seeds, asserts on the results with confidence bounds, and compares them against committed baselines in CI, so a change that quietly makes an algorithm worse fails the build.

## Contributing

Contributions, ideas and feedback on the specs are welcome. Please read [CONTRIBUTING.md](CONTRIBUTING.md) and the [Code of Conduct](CODE_OF_CONDUCT.md) first. To report a security issue, see [SECURITY.md](SECURITY.md).

## License

Copyright (C) 2026 Mountaineer contributors.

Mountaineer is free software: you can redistribute it and/or modify it under the terms of the [GNU Lesser General Public License, version 3](LICENSE), as published by the Free Software Foundation (SPDX: `LGPL-3.0-only`). The LGPL builds on the [GNU General Public License, version 3](COPYING), which is included as well.

In short: you can use Mountaineer from any application, including closed-source and commercial ones, without that application becoming LGPL. Changes to Mountaineer itself must be shared under the same licence.

This program is distributed in the hope that it will be useful, but WITHOUT ANY WARRANTY; without even the implied warranty of MERCHANTABILITY or FITNESS FOR A PARTICULAR PURPOSE. See the [LICENSE](LICENSE) file for details.
