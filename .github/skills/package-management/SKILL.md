---
name: package-management
description: Look up canonical NuGet package versions used in this repo before adding a PackageReference. Use when adding a new package to any .csproj, creating a new project, or checking which version of Microsoft.Extensions, Polly, FluentValidation, NUnit, FluentAssertions, NSubstitute, AutoFixture, Azure SDK, or other shared packages to use. Avoids drift and version-by-memory hallucination.
---
# Package Management
Single source of truth for which version of which package this repo uses. Prevents the failure
mode *"I added a package version with a number pulled from memory"*.

The repo uses **Central Package Management**: every version lives once, as a `PackageVersion` item in
the root [`Directory.Packages.props`](../../../Directory.Packages.props). Project files carry only
`<PackageReference Include="..." />`; a `Version` attribute there fails restore with `NU1008`.
`tests/Directory.Build.props` still adds the shared test packages to every test project, without
versions.
## When to use
- Adding a new `PackageReference` to any `.csproj`.
- Creating a new project that pulls in core dependencies.
- Checking which version is current for an upgrade or CVE fix.
- Resolving a `NU1605` / package-downgrade warning across projects.
## Procedure
1. **Check [`Directory.Packages.props`](../../../Directory.Packages.props)** for the existing
   `PackageVersion` pin.
2. **Check [`references/canonical-versions.md`](references/canonical-versions.md)** for anti-stack
   rules, family-alignment constraints, license caps, and package gotchas.
3. **If the package is already in `Directory.Packages.props`**, reuse it via a versionless
   `<PackageReference Include="<Package>" />`. Do not change its version unless a documented reason
   exists (e.g. CVE fix or aligned family bump).
4. **If the package is new**, pick a version aligned with the family already in
   `Directory.Packages.props` (e.g. for a new `Microsoft.Extensions.*` package, match the `10.0.x`
   line), add `<PackageVersion Include="<Package>" Version="<x.y.z>" />` in the matching
   `ItemGroup`, and add `<PackageReference Include="<Package>" />` to the project.
5. **Update `references/canonical-versions.md` only when adding a new rule, constraint, gotcha, or
   anti-stack entry** — never duplicate raw version numbers there.
## Key rules
- `Directory.Packages.props` is the single source of truth for package versions.
- One version per package for the whole repo. Do not use `VersionOverride` without a documented
  CVE or breaking-change reason next to it.
- Respect every family-alignment rule, license cap, and anti-stack restriction in
  `references/canonical-versions.md`.
- Source: [`nuget.org`](https://www.nuget.org/). No internal feed is configured for this repo.
- New external dependencies in `src/SolTechnology.Core.*` are a `CLAUDE.md §2` forbidden action
  — get user confirmation, check [`nuget-stats.json`](../../../nuget-stats.json), then add.
## Constraints
- DO NOT duplicate version tables into `canonical-versions.md` — keep version pins solely in
  `Directory.Packages.props`.
- DO NOT use this skill as a substitute for checking CVEs — that is `CLAUDE.md §6`.
- DO NOT replace `Newtonsoft.Json` with `System.Text.Json` in MessageBus or Hangfire-integrated
  code without a dated feature plan and current architecture update — both serializers have
  documented uses (see `references/canonical-versions.md`).
- DO NOT invent a freehand version or ignore the anti-stack when this skill is unavailable. STOP
  and tell the user `package-management` is required (CLAUDE.md §3).
