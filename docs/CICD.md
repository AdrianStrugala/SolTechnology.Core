# CI/CD

How `SolTechnology.Core` is built, tested, packed, and published to nuget.org. The primary automation
entry point is [`.github/workflows/publishPackages.yml`](../.github/workflows/publishPackages.yml).
Unlisting the deprecated ghost ids lives in a separate, manual-only workflow,
[`.github/workflows/unlistDeprecatedPackages.yml`](../.github/workflows/unlistDeprecatedPackages.yml),
so a normal release publish can never reach it. The manual release steps that CI cannot perform are
captured in the [release runbook](release-runbook-2.0.md).

---

## Pipeline — `Build, test and publish`

### Triggers

| Trigger | Build + test | Pack | DreamTravel tests | Publish |
|---|:---:|:---:|:---:|:---:|
| `pull_request` → `master` | ✅ | ✅ | ✅ | — |
| `push` → `master` | ✅ | ✅ | ✅ | — |
| `push` tag `v*` | ✅ | ✅ | ✅ | ✅ |
| `workflow_dispatch` | ✅ | ✅ | ✅ | — |

Publishing only from `v*` tags: the `publish` job runs only for a `refs/tags/v*` push, and the
build fails first if the tag does not match the package version. `workflow_dispatch` builds, tests
and packs but never publishes. Publishing uses NuGet Trusted Publishing (see the `publish` job), so
no long-lived nuget.org key is used for it. Unlisting the deprecated ghost ids is **not** part of
this pipeline — it lives in its own manual-only workflow (see below), so it can never run on a tag
or `master` push. The workflow token is read-only (`permissions: contents: read`).

### `build` job

1. Checkout + set up .NET 10 (`10.0.x`).
2. `dotnet workload restore SolTechnology.Core.slnx` — required before restore/build on a clean CI box.
3. Restore + `dotnet build SolTechnology.Core.slnx --no-restore`.
4. Test via `./.github/runTests.ps1` — runs every `tests/` project listed in the slnx and fails the
   job if any of them fails. The script resolves the slnx from its own location, so it works from
   any working directory, and it fails when `dotnet sln list` fails or finds no test project.
5. **slnx-membership guard** — every packable `src/*` project must be listed in
   `SolTechnology.Core.slnx`, otherwise the pack glob would silently skip it. Projects with
   `<IsPackable>false>` and the two deprecated ids kept out of the slnx (`Scheduler`, `Guards`) are
   excluded from the check.
6. **Pack** — enumerates `src/*.csproj` from `dotnet sln … list` and `dotnet pack -c Release` each into
   `./artifacts`.
7. **Tag guard** (tags only) — fails the build when the tag is not `v` + `<Version>` from
   [`src/Directory.Build.props`](../src/Directory.Build.props). The package version comes from the
   props file, not from the tag, and nuget.org versions can never be reused.
8. **Version guard** (every trigger) — fails unless the number of `*.nupkg` files equals the number of
   `src/` projects in the slnx, every file name ends in `.<Version>.nupkg`, and each has a matching
   `.snupkg`. The tag guard checks only `SolTechnology.Core`; this catches a project that overrides
   `<Version>` or one that failed to pack.
9. **Upload** — `*.nupkg` and `*.snupkg` are uploaded as the `nuget-packages` artifact.

### `dreamtravel-tests` job

Runs after `build` on every trigger and fails the workflow when a DreamTravel test fails. The
`build` job's test script walks only the `tests/` projects, so this job is where the reference
app's tests run on GitHub. It checks out the code again (the `build` artifact holds only the
packages), restores the workloads, and runs `dotnet test` on each DreamTravel test project: the
Commands, Queries, TravelingSalesmanProblem, and Ui unit tests, the GeolocationDataClients tests
(their paid Google and Michelin tests are `[Ignore]`d), and `DreamTravel.Component.Tests`, which
starts SQL Server through Testcontainers on the runner's Docker and fakes Google with WireMock.
`DreamTravel.E2E.Tests` is a placeholder and stays out. Every project runs even after a failure;
the job lists the failed ones at the end.

The job has `timeout-minutes: 30`, no `continue-on-error`, and no `if:`. It is not a required
status check, because `master` has no branch protection, but `publish` needs it, so a red or
skipped `dreamtravel-tests` also stops the tag publish. A failure that only shows on the Linux
runner is fixed in the tests or their fixtures, never by weakening the job.

### `publish` job

Runs after `build` and `dreamtravel-tests`, only for `v*` tags. It downloads the artifact, logs in
with `NuGet/login` and runs `dotnet nuget push ./artifacts/*.nupkg --skip-duplicate` with the key the
login returns. The push also sends the matching `.snupkg` symbol packages.

The credential is NuGet Trusted Publishing. The job's OIDC token buys a nuget.org API key that is
valid for one hour. Only `publish` gets `id-token: write`; the workflow default stays
`contents: read`. The nuget.org policy, owned by `AdrianStrugala`, names:

- repository `AdrianStrugala/SolTechnology.Core`, workflow file `publishPackages.yml`, no environment;
- scopes "new packages" and "new versions";
- glob `SolTechnology.Core*` or none. `SolTechnology.Core.*` does not match the base ID
  `SolTechnology.Core`, which is the first package the push sends.

The `NUGET_USER` repository secret holds the nuget.org profile name of the policy owner. Renaming
`publishPackages.yml` or moving the repository breaks the policy until it is edited; the move to the
`sol-technology` organization needs a new policy for the new owner. There is no environment and no
reviewer: the tag guard and the version guard replace them. To release, bump `<Version>` in `src/Directory.Build.props`, push it to `master`,
then push the tag `v<Version>`.

If `dreamtravel-tests` fails on a release tag, nothing has reached nuget.org yet: re-run the failed
job from the workflow run page (Re-run failed jobs) before re-tagging. A passing re-run lets
`publish` continue with the same tag.

## Unlisting deprecated packages — `Unlist deprecated packages`

A dedicated workflow, [`unlistDeprecatedPackages.yml`](../.github/workflows/unlistDeprecatedPackages.yml),
with **only** a `workflow_dispatch` trigger — no `push`, tag, or `pull_request` hook, so a release
publish can never reach it. Running it requires typing `UNLIST` into the `confirm` input
(`if: inputs.confirm == 'UNLIST'`); any other value skips the job. The job enumerates every
published version of the eight ghost ids — `ApiClient`, `Story`, `Scheduler`, `Guards`,
`BlobStorage`, `BlobStorage.Testing`, `Faker`, `Flow` — live from the flat-container index and
unlists each with `dotnet nuget delete`. The ids are **hardcoded** in the job, so even a
full-account key cannot unlist a supported package. The workflow token is read-only
(`permissions: contents: read`).

It needs `NUGET_API_KEY`, the only place that secret is used. Publishing no longer needs a key, so
for an unlist run create a short-lived nuget.org key with only the "Unlist package" scope and a glob
that covers only the ghost IDs. Save it as the secret, run the workflow, then delete the secret and
revoke the key.

## Supply chain — pinned actions and vulnerable packages

- Every `uses:` in `.github/workflows/` is pinned to a full commit SHA with the release it came from
  as a comment (`actions/checkout@<sha> # v4.4.0`). A moving tag such as `@v4` is not allowed;
  `grep -rnE "uses: [^@]+@v[0-9]" .github/workflows` must print nothing. Resolve a SHA with
  `git ls-remote https://github.com/<owner>/<action> 'refs/tags/vX.Y.Z^{}'` (the commit, not an
  annotated tag object; for a lightweight tag the plain ref is already the commit).
- There are no scheduled version-update PRs. NuGet packages and actions are updated by hand through
  the [package-management skill](../.github/skills/package-management/SKILL.md), and a floor change
  carries the `canonical-versions.md` and `CHANGELOG.md` updates from
  [CONTRIBUTING.md](../CONTRIBUTING.md#dependency-floors). Bump `upload-artifact` and
  `download-artifact` (which runs only on tags) together.
- After the tests, the `build` job runs
  `dotnet list SolTechnology.Core.slnx package --vulnerable --include-transitive` and fails on any
  vulnerable package, direct or transitive. The job gates `publish`, so a known CVE never reaches
  nuget.org. Resolve a finding, or an `NU1901`–`NU1904` warning, with the
  [dependency-audit skill](../.github/skills/dependency-audit/SKILL.md).
- Dependabot alerts (repository settings, no `dependabot.yml`) report a new advisory between runs.

---

## Versioning policy

- The shared package version lives once in [`src/Directory.Build.props`](../src/Directory.Build.props)
  as `<Version>2.0.0</Version>`, and no package overrides it. The Logging `1.2.0` exception of 1.x
  ended with 2.0.
- All packages move together. A consumer whose resolved `SolTechnology.Core.*` packages span more than
  one major gets the `SOLCORE001` warning.
- The deprecated ids (`Scheduler`, `Guards`) stay frozen at `0.5.0` and are `<IsPackable>false>`.
  `ApiClient`, `Story`, `BlobStorage`, `Faker`, `Flow` and `Authentication` have no source and stay at
  their last version.
- 1.x hotfixes branch from the `v1.0.0` tag.

To release, bump `<Version>`, push it to `master`, and follow the
[release runbook](release-runbook-2.0.md).

---

## Unlist vs. deprecate

| Action | What it does | Automatable? |
|---|---|---|
| **Unlist** (`dotnet nuget delete`) | Hides a version from search; still installable by exact version. | ✅ CI (`unlistDeprecatedPackages.yml` workflow). Undo (re-list) is web-UI only. |
| **Deprecate** | Adds the "deprecated" badge + successor message on nuget.org. | ❌ Web UI only — no `dotnet nuget deprecate` command or public API. Optional, not a release blocker. |

---

## `nuget-stats.json`

[`nuget-stats.json`](../nuget-stats.json) at the repo root is a **generated snapshot** of published
package metadata — a convenience cache for tooling and docs, not a source of truth. Do not hand-edit it.
