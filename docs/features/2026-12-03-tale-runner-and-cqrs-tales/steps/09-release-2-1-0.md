---
spec: 2026-12-03-tale-runner-and-cqrs-tales
step: 09
status: to-do
---

# Step 09: Bump to 2.1.0 and write the changelog

## Summary
Raise the shared version to `2.1.0` and record the release in `CHANGELOG.md`. The breaking Tale
change goes first, under `### Breaking`. The owner confirmed the §2 version bump and chose `2.1.0`
over `3.0.0` for this breaking change: "2.0 was published today and nobody uses it yet". This step
edits `src/Directory.Build.props`, a premortem trigger (step 00). The owner tags `v2.1.0` before the
org transfer (Q10).

## Affected components
- `src/Directory.Build.props` — EDIT — `<Version>2.0.0</Version>` → `<Version>2.1.0</Version>`.
- `CHANGELOG.md` — EDIT — new `## [2.1.0] - <release date>` section above `## [2.0.0] - 2026-12-03`.
- `docs/CICD.md` — EDIT — § Versioning policy (line 136): `<Version>2.0.0</Version>` → `<Version>2.1.0</Version>`.

## Changes
- `<Version>2.1.0</Version>`, and nothing else in the props file.
- `CHANGELOG.md` `[2.1.0]` section:
  - Lead: "A minor release with one breaking change in `SolTechnology.Core.Tale`, shipped as 2.1.0 because 2.0.0 was published the same day. All 20 packages move to 2.1.0 together; upgrade them at once (a 2.0 `SolTechnology.Core.CQRS` next to a 2.1 `SolTechnology.Core` fails with `CS0433`, and a 2.0 direct reference under a 2.1 dependent fails with `NU1605`). Link the migration guide, `docs/migration-2.0.md#upgrading-from-20-to-21`." Link the feature record `docs/features/2026-12-03-tale-runner-and-cqrs-tales.md`.
  - `### Breaking`:
    - **Tale:** `TaleHandler<TInput, TContext, TOutput>` is removed, including its `IServiceProvider` constructor, `Context` and `Handle`. Tales derive from `Tale<TInput, TContext, TOutput>`, which has no framework constructor parameters, and run through `ITaleRunner`. `TaleManager.StartStory` / `ResumeStory` constrain `THandler` to `Tale<…>`.
    - **Tale:** `AddSolTale` throws at registration when a scanned tale's input is an `IQuery<T>` or `ICommand<T>` whose `T` is not the tale's output, so a host that started on 2.0 can fail at start.
    - **Tale:** `AddSolTale` throws at registration when two scanned tales read the same query or command; a hand-written handler for the same request takes precedence over the tale (premortem M1).
    - **Tale:** `AddSolTale` throws at registration when a tale's input implements a CQRS contract from a `SolTechnology.Core.CQRS` older than 2.1 (premortem M5).
  - `### Added`:
    - **Tale:** `ITaleRunner`, registered by `AddSolTale`.
    - **Tale:** `AddSolTale` registers `IQueryHandler` / `ICommandHandler` for every tale whose input is an `IQuery<T>`, `ICommand<T>` or `ICommand` (a void command returns `Result`).
  - `### Changed`:
    - **Core, CQRS:** `IQuery<T>`, `ICommand`, `ICommand<T>`, `IQueryHandler<,>`, `ICommandHandler<>`, `ICommandHandler<,>` and `Nothing` move to the `SolTechnology.Core` assembly. Their namespace stays `SolTechnology.Core.CQRS`, and `SolTechnology.Core.CQRS` forwards them, so no code change is needed.
- `CHANGELOG.md` lines use the existing bold-module style and no change IDs (this feature has none).

## Acceptance criteria
- [ ] `dotnet msbuild src/SolTechnology.Core/SolTechnology.Core.csproj -getProperty:Version -nologo` prints `2.1.0`.
- [ ] Packing every `src/*.csproj` listed by `dotnet sln SolTechnology.Core.slnx list` into `./artifacts` yields exactly 20 `.nupkg` files, all `*.2.1.0.nupkg` (the workflow's "every package carries the release version" guard).
- [ ] `dotnet build SolTechnology.Core.slnx --no-incremental`, then `pwsh ./.github/runTests.ps1`, passes.
- [ ] `grep -n "2\.0\.0" docs/CICD.md` returns nothing (line 136 is its only match today).
- [ ] `CHANGELOG.md` relative links resolve, including `docs/migration-2.0.md#upgrading-from-20-to-21`.
- [ ] Pre-tag owner checks, recorded in Deviations:
  - the repository is still `AdrianStrugala/SolTechnology.Core` (Q10);
  - the nuget.org policy still lists scope "new versions" (Q7).

## Open questions
- none

## Deviations
