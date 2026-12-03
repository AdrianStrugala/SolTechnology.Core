---
spec: 2026-12-03-tale-runner-and-cqrs-tales
step: 05
status: to-do
---

# Step 05: Migrate DreamTravel tales

## Summary
Move the reference app to the final shape. `CalculateBestPathTale` becomes a story-only `Tale<,,>`
that `IMediator` reaches through the `AddSolTale` adapter, with no hand-written `IQueryHandler`.
`SampleOrderWorkflowTale` loses its constructor. `CityDomainService` stops being a tale: its save
flow becomes `SaveCityTale`, which the service runs through `ITaleRunner` (owner decision, design
point 4).

## Affected components
- `sample-tale-code-apps/DreamTravel/src/LogicLayer/DreamTravel.Queries/CalculateBestPath/CalculateBestPathTale.cs` — EDIT — new header.
- `sample-tale-code-apps/DreamTravel/src/LogicLayer/DreamTravel.Workflows/SampleOrderWorkflow/SampleOrderWorkflowTale.cs` — EDIT — no constructor.
- `sample-tale-code-apps/DreamTravel/src/LogicLayer/DreamTravel.DomainServices/CityDomain/CityDomainService.cs` — EDIT — no longer a tale; injects `SaveCityTale` and `ITaleRunner`.
- `sample-tale-code-apps/DreamTravel/src/LogicLayer/DreamTravel.DomainServices/CityDomain/SaveCityTale/` — DELETE (folder, after `git mv` of its files to `CityDomain/SaveCity/`; decision D10):
  - `SaveCityInput.cs`, `SaveCityNarration.cs`, `SaveCityResult.cs` → `CityDomain/SaveCity/`, namespace `DreamTravel.DomainServices.CityDomain.SaveCity`;
  - `Chapters/AssignAlternativeNameChapter.cs`, `Chapters/IncrementSearchCountChapter.cs`, `Chapters/LoadCityForSave.cs`, `Chapters/PersistCity.cs` → `CityDomain/SaveCity/Chapters/`, namespace `…CityDomain.SaveCity.Chapters`.
- `sample-tale-code-apps/DreamTravel/src/LogicLayer/DreamTravel.DomainServices/CityDomain/SaveCity/SaveCityTale.cs` — NEW — `SaveCityTale`.
- `sample-tale-code-apps/DreamTravel/tests/Component/Trips/PerformanceTests.cs` — EDIT — line 49 calls `_sut.Handle(…)` on `CalculateBestPathTale`, which no longer has `Handle`; without this edit the component test project does not compile.

## Changes
- `CalculateBestPathTale`:
  - `public class CalculateBestPathTale(ILogger<CalculateBestPathTale> logger) : Tale<CalculateBestPathQuery, CalculateBestPathContext, CalculateBestPathResult>`;
  - remove `IQueryHandler<…>` and `IServiceProvider`; `Tell()` stays unchanged (it uses `logger` in `WhenLost`);
  - keep `using SolTechnology.Core.CQRS;` only if still used.
- `SampleOrderWorkflowTale`: `public class SampleOrderWorkflowTale : Tale<SampleOrderInput, SampleOrderContext, SampleOrderResult>` with no constructor (its logger only fed the base class). `SampleOrderInput` is neither a query nor a command, so no adapter is registered.
- `SaveCityTale`: `public class SaveCityTale : Tale<SaveCityInput, SaveCityContext, SaveCityResult>`. It holds the `Tell()` and XML `<summary>` moved verbatim from `CityDomainService.cs:136-145`. `SaveCityInput` is neither a query nor a command, so no adapter is registered.
- `CityDomainService`:
  - becomes `public class CityDomainService(ICityMapper cityMapper, DreamTripsDbContext dbContext, IGoogleHTTPClient googleHTTPClient, SaveCityTale saveCityTale, ITaleRunner taleRunner) : ICityDomainService`, which is 5 dependencies (Guide §9.4); drop the unused `ILogger<CityDomainService>`;
  - `Save` calls `var result = await taleRunner.Run(saveCityTale, new SaveCityInput { City = city });` and keeps the existing throw on failure;
  - `Get` overloads stay unchanged.
- `DreamTravel.DomainServices/ModuleInstaller.cs` stays unchanged: `AddSolTale(assemblies: typeof(CityDomainService).Assembly)` registers `SaveCityTale` (transient) and `ITaleRunner`, and `AddScoped<ICityDomainService, CityDomainService>()` keeps working.
- `DreamTravel.Queries/ModuleInstaller.cs` stays unchanged: `AddSolTale` registers the `CalculateBestPathQuery` adapter, and `RegisterQueriesFromAssembly` still finds `CalculateBestPathQueryValidator`.
- The duplicate `using SolTechnology.Core.Tale;` lines in `SampleOrderWorkflowTale.cs` and `CityDomainService.cs` predate this change: drop the one in `CityDomainService.cs`, whose usings this step rewrites anyway, and report the other (CLAUDE.md §1.3). The file name `SaveCityNarration.cs`, which holds `SaveCityContext`, predates this change: report it, do not rename it.
- The save runs are direct, never persisted, so the changed chapter type names leave no stored history behind (decision D10).
- `PerformanceTests` is pre-existing dead code: no `[Test]`, and `_sut` is never assigned. Keep it compiling with the smallest edit, and report it (CLAUDE.md §1.3):
  - add `private readonly ITaleRunner _taleRunner = null!;` next to `_sut` (`= null!` avoids new CS0649 / CS8618 warnings);
  - line 49 becomes `var result = await _taleRunner.Run(_sut, new CalculateBestPathQuery { Cities = cities });`;
  - add `using SolTechnology.Core.Tale;`.
- Observable sample-app change, recorded in Deviations: `CityDomainService.Save` now logs under category `DreamTravel.DomainServices.CityDomain.SaveCity.SaveCityTale`, its log scope value `TaleHandler` is `SaveCityTale`, and its Chronicle step is `Tale SaveCityTale` (was `CityDomainService`). No DreamTravel test asserts these values.

## Acceptance criteria
- [ ] `dotnet build SolTechnology.Core.slnx --no-incremental` succeeds with no new warning.
- [ ] `grep -rn "IServiceProvider\|TaleHandler<\|IQueryHandler<CalculateBestPath" sample-tale-code-apps/DreamTravel/src --include=*.cs` matches only `Program.cs:214` (`LogAvailableEndpoints`, not a tale).
- [ ] `grep -rn "\.Handle(" sample-tale-code-apps/DreamTravel/tests/Component/Trips/PerformanceTests.cs` returns nothing.
- [ ] `dotnet test sample-tale-code-apps/DreamTravel/tests/Component` passes (Docker required for Testcontainers), including:
  - `Trips/CalculateBestPathV1Tests` and `Trips/CalculateBestPathFeatureTest` (mediator → adapter → tale);
  - `Trips/FindCityAndSaveDetailsTest` (`CityDomainService.Save` → runner → `SaveCityTale`);
  - `SampleOrderWorkflow/SampleOrderWorkflowTests` and `SQLiteTests/SampleOrderWorkflowSQLiteTests`.
- [ ] `dotnet test sample-tale-code-apps/DreamTravel/tests/Unit/DreamTravel.Queries.UnitTests` passes.
- [ ] `ContractTests.ContractTest_reviewChangesToTheApi.verified.txt` is unchanged.

## Open questions
- none

## Deviations
