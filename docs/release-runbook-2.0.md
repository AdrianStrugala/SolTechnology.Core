# Release runbook - 2.0.0

Steps for publishing the 20 `SolTechnology.Core.*` packages at `2.0.0`.
[`publishPackages.yml`](../.github/workflows/publishPackages.yml) builds, tests, packs and publishes. The
nuget.org steps after it are web-UI only.

Publishing is tag-only. The `publish` job runs only for a `v*` tag, after `build` and `dreamtravel-tests`
pass. There is no environment and no reviewer: the tag guard is the gate. It fails the run when the tag
is not `v` plus `<Version>` from `src/Directory.Build.props`.

2.0.0 publishes with the `NUGET_API_KEY` repository secret. Trusted Publishing replaces the key after
the move to the `sol-technology` organization.

Consumers upgrade with the [migration guide](migration-2.0.md).

---

## 1. Pre-tag checklist

Run it on the exact commit `<sha>` you will tag.

1. `git merge-base --is-ancestor <sha> origin/master` succeeds, and the GitHub run for `<sha>` is green
   (`build`, `dreamtravel-tests`).
2. `git show <sha>:src/Directory.Build.props | grep "<Version>"` shows `2.0.0`.
3. On nuget.org, the `NUGET_API_KEY` key is not expired, its glob covers `SolTechnology.Core.*`, and it has
   the "Push new packages and package versions" scope. `SolTechnology.Core.Auth` is a new ID, so a key
   that can only push new versions fails on it.
4. No Dependabot PR has merged since the last green run without its floor line in `CHANGELOG.md`.
5. Tag exactly:
   ```bash
   git tag -a v2.0.0 <sha> -m "SolTechnology.Core 2.0.0"
   git push origin v2.0.0
   ```
   Check that a `Build, test and publish` run starts for `v2.0.0`. A tag spelled `V2.0.0` or `2.0.0` starts
   no run, and `v2.0` fails the tag guard.

---

## 2. Failure handling

`dotnet nuget push ./artifacts/*.nupkg` stops at the first failed package. The files go in name order:
`SolTechnology.Core.2.0.0.nupkg` is first and `SolTechnology.Core.Auth.2.0.0.nupkg` is about fifth. A key
that rejects the new ID leaves a few packages published and the rest missing. To recover:

1. Fix the cause: the key scope, the glob, or an expired key (create a new key and update the secret).
2. Use **Re-run failed jobs** on the same run. The artifact is reused, and `--skip-duplicate` skips what is
   already up.
3. Never delete and re-push the tag after any package reached nuget.org.

---

## 3. Verify the publish

- [ ] The `publish` job for `v2.0.0` succeeded.
- [ ] Each of the 20 package pages shows version `2.0.0`, the package icon, and its README. The README links
      are absolute and point at `docs/` on the `v2.0.0` tag.
- [ ] `SolTechnology.Core.Auth` exists at `2.0.0`. It is a new ID, the rename of
      `SolTechnology.Core.Authentication`.
- [ ] A fresh `dotnet new web` project outside the repository builds the `README.md` quick start with
      `dotnet add package SolTechnology.Core.CQRS --version 2.0.0`.

---

## 4. nuget.org (manual, web UI)

1. `SolTechnology.Core.Auth`: check that `AdrianStrugala` is an owner, so `update-nuget-stats.yml` and the
   README totals include it.
2. `SolTechnology.Core.Authentication`: deprecate every version (*Manage package → Deprecation*):
   - reason "Legacy";
   - alternate package `SolTechnology.Core.Auth`, any version;
   - message: "Renamed to SolTechnology.Core.Auth in 2.0. SOLCORE001 names this package until you switch.
     See https://github.com/AdrianStrugala/SolTechnology.Core/blob/master/docs/migration-2.0.md."

   Deprecate only, do not unlist. Check that the page is `...Authentication`, not `...Auth`.
3. Optional: hide the older ghost IDs from search with the `Unlist deprecated packages` workflow
   ([`unlistDeprecatedPackages.yml`](../.github/workflows/unlistDeprecatedPackages.yml)), `confirm = UNLIST`.
   Its hardcoded IDs overlap none of the 20 live packages. Re-listing is web-UI only.

---

## 5. Post-release

- [ ] The `README.md` badges show `2.0.0`, including `SolTechnology.Core.Auth`.
