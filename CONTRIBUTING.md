# Contributing to Mountaineer

Thanks for your interest in Mountaineer. The specs in [`openspec/`](openspec) are the source of truth, and v0.1.0 implements them. Feedback on the specs, bug reports and pull requests are all welcome.

## Ways to contribute

- **Discuss a spec:** open an issue that names the spec and section.
- **Report a bug:** use the bug report template.
- **Suggest a feature:** use the feature request template, and say which problem it solves.
- **Send a pull request:** for anything beyond a small fix, open an issue first so we can agree on the approach.

## Building

The repository is laid out for more than one language. Specs, docs and the version are shared; each language's code has its own folder.

| Path | Contents |
| --- | --- |
| [`dotnet/`](dotnet) | The .NET packages, tests, benchmarks and samples. |
| [`docs/`](docs) | The source of the [documentation site](https://briggsyj.github.io/mountaineer/). |
| [`openspec/`](openspec) | The specs every implementation follows. |
| [`VERSION`](VERSION) | The one version number all packages are released under. |

To build the .NET packages, install the .NET 8 and .NET 10 SDKs, then:

```bash
cd dotnet
dotnet build
dotnet test --filter "Category!=Quality"       # unit tests, net8.0 and net10.0
dotnet test tests/Mountaineer.QualityTests      # quality and baseline tests
dotnet run -c Release --project benchmarks/Mountaineer.Benchmarks -- --filter '*'
```

## Documentation

The [documentation site](https://briggsyj.github.io/mountaineer/) is built from [`docs/`](docs) with [Zensical](https://zensical.org/) and published when a change to it reaches `main`. To preview it, with Python 3.10 or later:

```bash
python3 -m venv .venv
. .venv/bin/activate                            # on Windows: .venv\Scripts\activate
pip install -r requirements-docs.txt
zensical serve                                  # http://localhost:8000
zensical build --clean --strict                 # what CI runs; fails on broken links
```

- Add each new page to `nav` in [`zensical.toml`](zensical.toml).
- Compile and run any code you add or change. CI does not check the examples.
- Link to files outside `docs/` with full GitHub URLs, because they are not part of the site.
- Keep the root README short. Details belong on the site.
- The package readmes in `dotnet/src/*/README.md` are shown on NuGet, so use plain Markdown and full URLs there.

## Specs

Specs live in [`openspec/`](openspec) and are managed with [OpenSpec](https://github.com/Fission-AI/OpenSpec). Agreed behaviour is in `openspec/specs/<capability>/spec.md`, with design detail and open questions alongside in `design.md`. Proposed changes are in `openspec/changes/<change>/`.

To propose a change to behaviour:

1. Install the CLI: `npm install -g @fission-ai/openspec@latest` (Node.js 22.20 or later).
2. Create a change with `openspec new change <name>`, or the `/openspec-propose` skill if you use Claude Code. Write its proposal, spec delta, design and tasks.
3. Run `openspec validate --all --strict` and open a pull request.
4. Once the change is implemented and merged, archive it with `openspec archive <name>` so `openspec/specs` stays the source of truth.

## Pull requests

1. Fork the repo and create a branch from `main`.
2. Keep each pull request focused on one change.
3. Add or update tests for any behaviour change.
4. For .NET changes, run `dotnet build` and `dotnet test` in `dotnet/` before pushing. If you change algorithm behaviour, also run `dotnet test tests/Mountaineer.QualityTests` and commit any intended baseline changes.
5. Update docs and specs if your change affects them, and run `openspec validate --all --strict`.
6. Fill in the pull request template.

Review comments use [Conventional Comments](https://conventionalcomments.org/) (`issue:`, `suggestion:`, `nitpick (non-blocking):` and so on). AI coding agents should also read [AGENTS.md](AGENTS.md).

## Coding style

- Follow the settings in [`.editorconfig`](.editorconfig).
- Public APIs need XML doc comments.
- Tests that depend on randomness must use fixed seeds.

## Releasing

Releases are cut by CI from `main`: bump the number in [`VERSION`](VERSION), which every language shares, and add release notes, or run the Release workflow by hand for a pre-release. See [docs/releasing.md](docs/releasing.md).

## Code of Conduct

This project follows the [Code of Conduct](CODE_OF_CONDUCT.md). By taking part you agree to uphold it.

## License

By contributing, you agree that your contributions are licensed under the project's licence, the [GNU Lesser General Public License, version 3](LICENSE) (`LGPL-3.0-only`).
