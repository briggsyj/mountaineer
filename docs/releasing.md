# Releasing

Releases are cut by CI from `main`. Nobody pushes tags by hand. The version in [`Directory.Build.props`](../Directory.Build.props) is the single source of truth.

## Versions

Mountaineer follows [Semantic Versioning 2.0](https://semver.org/).

| Kind | Example | GitHub release |
| --- | --- | --- |
| Stable | `0.2.0`, `1.0.0` | Marked as the latest release. Needs notes in `docs/releases/v<version>.md`. |
| Pre-release | `1.0.0-alpha.1`, `1.0.0-beta.2`, `1.0.0-rc.1` | Marked as a pre-release, never as latest. Notes are optional; without a file, GitHub generates them from merged pull requests. |
| CI build | `1.0.0-ci.123` | Not released. Every CI run uploads packages with this suffix as a `packages` artifact, for trying out a change. |

Use `alpha` for incomplete features, `beta` once the API is settled, and `rc` for a build you would ship unless a bug turns up. NuGet orders these correctly (`alpha` < `beta` < `rc` < stable), as long as the number after the dot is used.

## Cutting a stable release

1. In one pull request, set `<Version>` in `Directory.Build.props` to the new version and add `docs/releases/v<version>.md`. CI fails if a stable version has no notes file.
2. Merge it. Once every CI job passes on `main`, CI runs the Release workflow, which tags `v<version>`, packs both packages, attests them and creates the GitHub release with the `.nupkg` and `.snupkg` files attached.

## Cutting a pre-release

Either way, the pre-release is built from a `main` commit that passed CI.

- **From the Actions tab (no pull request needed):** run the **Release** workflow on `main` and enter a suffix such as `rc.1`. It releases `<Version>-rc.1`, where `<Version>` is the next stable version already in `Directory.Build.props`. Run it again with `rc.2` after more fixes land.
- **From a version bump:** set `<Version>` to, for example, `1.0.0-rc.1` and merge. Use this when the pre-release needs its own notes file.

When the last pre-release is good, cut the stable release as above.

## Checking a release

Packages are attested with [build provenance](https://docs.github.com/actions/security-for-github-actions/using-artifact-attestations) once the repository is public:

```bash
gh attestation verify Mountaineer.1.0.0.nupkg --repo briggsyj/mountaineer
```

## Publishing to NuGet

Not enabled yet. The Release workflow has a `nuget` job that is skipped until it is turned on. It uses [NuGet trusted publishing](https://learn.microsoft.com/nuget/nuget-org/trusted-publishing), so no API key is stored in the repository. To turn it on:

1. On nuget.org, add trusted publishing policies for this repository with environment `nuget`: one for workflow file `ci.yml` (automatic releases, where CI calls `release.yml`) and one for `release.yml` (manual pre-releases). Check the first publish; if nuget.org matches reusable workflows differently, adjust the policies.
2. In the repository settings, create an environment called `nuget`. Add required reviewers if each publish should wait for approval.
3. Add repository variables `NUGET_USER` (the nuget.org account name, not the email address) and `NUGET_PUBLISH` set to `true`.

From then on, each release, stable and pre-release alike, is also pushed to NuGet. Pushed versions cannot be deleted from nuget.org, only unlisted.
