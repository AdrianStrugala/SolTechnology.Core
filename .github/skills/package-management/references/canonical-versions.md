# Package rules and anti-stack

Package versions live in one place: the root [`Directory.Packages.props`](../../../../Directory.Packages.props)
(Central Package Management). This file holds the rules, family-alignment constraints, known
gotchas, and anti-stack that XML pins alone do not express. Do not duplicate per-package version
tables here.

## Build foundation and shared framework

- **Single source of truth for versions:** every `PackageVersion` lives in the root
  `Directory.Packages.props`. Project files carry only versionless `<PackageReference Include="..." />`.
- **Zero-dependency base package:** `src/Directory.Build.props` adds no `PackageReference`. Each
  module declares only what it compiles against so `SolTechnology.Core` ships with zero dependencies.
- **ASP.NET Core shared framework:** projects with
  `<FrameworkReference Include="Microsoft.AspNetCore.App" />` get ASP.NET and `Microsoft.Extensions.*`
  types from the shared framework and must not reference them separately (`NU1510`).
- **SourceLink:** ships inside the .NET SDK and is enabled through MSBuild properties in
  `src/Directory.Build.props`. Do not add `Microsoft.SourceLink.GitHub`.
- **Default serializer:** `System.Text.Json` is built into `net10.0` — no `PackageReference` needed.

## Family alignment and constraints

- **`Microsoft.Extensions.*`:** keep shared-framework packages on the same `10.0.x` minor.
  `Microsoft.Extensions.Http.Resilience`, `Microsoft.Extensions.ServiceDiscovery`,
  `Microsoft.Extensions.TimeProvider.Testing`, and `Microsoft.Extensions.Diagnostics.Testing` ship
  on the separate `dotnet/extensions` cadence and do not share the `10.0.x` minor.
- **Keep multi-package families on matching versions:**
  - `Testcontainers` and `Testcontainers.*` (`PostgreSql`, `Redis`, `Azurite`, `ServiceBus`).
    MSSQL uses the generic builder (no `Testcontainers.MsSql`).
  - `Swashbuckle.AspNetCore`, `.SwaggerGen`, `.SwaggerUI`.
  - `Asp.Versioning.Mvc` and `.ApiExplorer`.
  - `Microsoft.EntityFrameworkCore`, `.Design`, `.InMemory`, `.SqlServer`.
  - `Hangfire.Core`, `.AspNetCore`, `.NetCore`, `.SqlServer`.
  - `WireMock.Net` and `WireMock.Net.StandAlone`.
  - `Aspire.Hosting.AppHost`, `Aspire.Hosting.SqlServer`, and the `Aspire.AppHost.Sdk` version in
    `DreamTravel.Aspire.csproj`.
  - `OpenTelemetry.Extensions.Hosting` and `OpenTelemetry.Exporter.OpenTelemetryProtocol`
    (`OpenTelemetry.Instrumentation.*` packages release on their own cadence).
  - `Azure.Storage.Blobs` across runtime and testing kits.
- **Health checks in libraries:** use framework-agnostic `Microsoft.Extensions.Diagnostics.HealthChecks`
  in `src/` modules, not `Microsoft.AspNetCore.Diagnostics.HealthChecks`.
- **Test-only / sample-only packages:** `Hangfire.InMemory` is for tests and DreamTravel only —
  never reference it from a shipped `src/` package. Wire `coverlet.collector` with
  `PrivateAssets="all"`.
- **License cap:** `FluentAssertions` stays on `7.x` (8.x switched to a commercial license).
- **Transitive CVE overrides:** last resort only, with user confirmation (`CLAUDE.md §2`/`§6`).
  Inspect the parent `.nuspec` first (`api.nuget.org/v3-flatcontainer/<id>/<ver>/<id>.nuspec`).
  When an override is required, place it at the seam `.csproj` with an inline comment naming the
  advisory and the removal trigger, and remove it as soon as the parent fixes the transitive range.

## Known package gotchas

- **`Swashbuckle.AspNetCore` 10.x (`Microsoft.OpenApi` v2):** model types live under
  `Microsoft.OpenApi` (not `Microsoft.OpenApi.Models`), and `*Reference` wrappers (e.g.
  `OpenApiSecuritySchemeReference(id, hostDocument)`) replace settable `.Reference` properties.
  Pass the document parameter in `AddSecurityRequirement(doc => ...)` or the security key serializes
  as `{}`.
- **`bunit` 2.x:** `Bunit.Web` was merged into `bunit` — adding both causes `TestContext` CS0433.
  Use `Render<T>` instead of obsolete `RenderComponent<T>`.
- **`Neo4j.Driver` 6.x:** `IDriver` implements `IAsyncDisposable` directly — dispose via
  `await Driver.DisposeAsync()`.
- **`WireMock.Net` 2.x:** `IResponseBuilder` was split into sub-interfaces (`IBodyResponseBuilder`,
  `ICallbackResponseBuilder`, `IResponseProvider`, `IWebSocketResponseBuilder`) using
  `IResponseMessage` and 4-arg `ProvideResponseAsync`.
- **`Microsoft.SqlServer.DacFx` + `Microsoft.Data.SqlClient` 7.x:** DacFx 170.x still references
  `MsalUiRequiredException`, which SqlClient 7 dropped; `Microsoft.Identity.Client` stays referenced
  until DacFx depends on SqlClient >= 7.

## Anti-stack — never add to this repo

| Package | Reason |
|---|---|
| `Microsoft.Azure.ServiceBus` | Deprecated. Use `Azure.Messaging.ServiceBus`. |
| `Moq` / `AutoFixture.AutoMoq` | Use `NSubstitute` and `AutoFixture.AutoNSubstitute`. |
| `Polly` v7.x | Use Polly v8. |
| `AutoMapper` | Hand-rolled mappers per `ClaudeCodingGuide §5`. |
| `Newtonsoft.Json` in new code | Use `System.Text.Json`. Only exceptions: `MessageBus` Service Bus payloads and Hangfire-integrated paths. |
| `xUnit` in new test projects | NUnit-only convention. `tests/SolTechnology.Core.Guards.Tests` is a legacy project excluded from `SolTechnology.Core.slnx`, not a pattern to copy. |
| `FluentAssertions` 8.x+ | Commercial license. Stay on `7.x`. |
| `Microsoft.SourceLink.GitHub` | Built into the .NET SDK via `src/Directory.Build.props`. |
| `SQLitePCLRaw.bundle_green` | Unmaintained past 2.1.11 (CVE-2025-6965). Use `SQLitePCLRaw.bundle_e_sqlite3`. |
| `Bunit.Web` | Merged into `bunit` 2.x (causes CS0433 on `TestContext`). |

