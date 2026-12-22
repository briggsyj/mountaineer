# Installation

Mountaineer comes as two packages. Both target .NET 8 and .NET 10, and neither has third-party dependencies.

| Package | Purpose |
| --- | --- |
| `Mountaineer` | Search algorithms, problem interfaces, cooling schedules, stop rules and `Rng`. |
| `Mountaineer.Testing` | Statistical trials, assertions and regression baselines, for any test framework. |

!!! note "Not on NuGet yet"

    Packages are published as [GitHub releases](https://github.com/briggsyj/mountaineer/releases) only for now, so you install them from a local folder.

1. Download the `.nupkg` files from the [latest release](https://github.com/briggsyj/mountaineer/releases) into a folder such as `./packages`.
2. Add that folder as a package source:

    ```bash
    dotnet nuget add source "$(pwd)/packages" --name mountaineer-local
    ```

3. Add the packages to your projects:

    ```bash
    dotnet add package Mountaineer --prerelease --source mountaineer-local

    # In test projects:
    dotnet add package Mountaineer.Testing --prerelease --source mountaineer-local
    ```

## Verify a download

Each release has build provenance attestations, which prove that the packages were built by this repository's CI. Check one with the [GitHub CLI](https://cli.github.com/):

```bash
gh attestation verify <file> --repo briggsyj/mountaineer
```

Releases also include symbol packages (`.snupkg`) for debugging.

## Build from source

See [CONTRIBUTING.md](https://github.com/briggsyj/mountaineer/blob/main/CONTRIBUTING.md#building).
