# Contributing to Mountaineer

Thanks for your interest in Mountaineer. The specs in [`openspec/`](openspec) are the source of truth, and v0.1.0 implements them. Feedback on the specs, bug reports and pull requests are all welcome.

## Ways to contribute

- **Discuss a spec:** open an issue that names the spec and section.
- **Report a bug:** use the bug report template.
- **Suggest a feature:** use the feature request template, and say which problem it solves.
- **Send a pull request:** for anything beyond a small fix, open an issue first so we can agree on the approach.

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
4. Run `dotnet build` and `dotnet test` locally before pushing. If you change algorithm behaviour, also run `dotnet test tests/Mountaineer.QualityTests` and commit any intended baseline changes.
5. Update docs and specs if your change affects them, and run `openspec validate --all --strict`.
6. Fill in the pull request template.

Review comments use [Conventional Comments](https://conventionalcomments.org/) (`issue:`, `suggestion:`, `nitpick (non-blocking):` and so on). AI coding agents should also read [AGENTS.md](AGENTS.md).

## Coding style

- Follow the settings in [`.editorconfig`](.editorconfig).
- Public APIs need XML doc comments.
- Tests that depend on randomness must use fixed seeds.

## Releasing

Releases are cut by CI. To release, change `<Version>` in [`Directory.Build.props`](Directory.Build.props) and add notes as `docs/releases/v<version>.md` in the same pull request. Once CI passes on `main`, the Release workflow tags `v<version>`, packs both packages and creates a GitHub release with them attached. Versions below 1.0 and versions with a suffix are marked as pre-releases. Nothing is published to NuGet yet.

## Code of Conduct

This project follows the [Code of Conduct](CODE_OF_CONDUCT.md). By taking part you agree to uphold it.

## License

By contributing, you agree that your contributions are licensed under the project's licence, the [GNU Lesser General Public License, version 3](LICENSE) (`LGPL-3.0-only`).
