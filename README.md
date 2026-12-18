# Mountaineer

A hill-climbing optimisation library for .NET.

> **Status:** early design. There is no code or NuGet package yet. The specs in [`docs/specs`](docs/specs) describe what is planned.

## Packages (planned)

| Package | Purpose |
| --- | --- |
| `Mountaineer` | Core hill-climbing algorithms and abstractions. |
| `Mountaineer.Testing` | Statistical test runner, quality assertions and regression baselines for stochastic optimisers. See the [spec](docs/specs/mountaineer-testing.md). |
| `Mountaineer.Testing.Xunit` / `.NUnit` | Optional thin adapters for xUnit and NUnit. |

## Why Mountaineer.Testing?

Hill climbers are random, so one passing run proves little. `Mountaineer.Testing` runs an algorithm many times with fixed seeds, asserts on the results with confidence bounds, and compares them against committed baselines in CI, so a change that quietly makes an algorithm worse fails the build.

## Contributing

Contributions, ideas and feedback on the specs are welcome. Please read [CONTRIBUTING.md](CONTRIBUTING.md) and the [Code of Conduct](CODE_OF_CONDUCT.md) first. To report a security issue, see [SECURITY.md](SECURITY.md).

## License

[MIT](LICENSE)
