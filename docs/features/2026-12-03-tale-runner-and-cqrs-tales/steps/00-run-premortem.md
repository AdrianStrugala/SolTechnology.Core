---
spec: 2026-12-03-tale-runner-and-cqrs-tales
step: 00
status: done
---

# Step 00: Run premortem

## Summary
Run the [`premortem`](../../../../.github/skills/premortem/SKILL.md) skill on this plan in a session
that did not author it, after plan review, and before step 01 starts.
The premortem is mandatory under CLAUDE.md §4: steps 02 and 03 edit
`src/SolTechnology.Core.Tale/ModuleInstaller.cs`, and step 09 edits `src/Directory.Build.props`.
Record the verdict in the brief's `premortem:` frontmatter. This file only frames the run; it holds
no risk analysis.

## Affected components
- `src/SolTechnology.Core`, `src/SolTechnology.Core.CQRS`: contracts move and type forwards ([step 01](01-move-cqrs-contracts-to-core.md)).
- `src/SolTechnology.Core.Tale`: `Tale<,,>`, `ITaleRunner`, the run move, `TaleManager` ([step 02](02-add-tale-class-and-runner.md)); CQRS adapters and the mismatch check ([step 03](03-register-cqrs-adapters.md)); `TaleHandler` removal ([step 06](06-remove-tale-handler.md)).
- `tests/SolTechnology.Core.Tale.Tests`: migration ([step 04](04-migrate-core-tale-tests.md)).
- `sample-tale-code-apps/DreamTravel`: three tales and the `SaveCity` split ([step 05](05-migrate-dreamtravel-tales.md)).
- `docs/`, `README.md`, migration guide, AI guidance ([step 07](07-update-public-docs.md), [step 08](08-update-ai-guidance.md)).
- `src/Directory.Build.props`, `CHANGELOG.md`, `docs/CICD.md` ([step 09](09-release-2-1-0.md)).
- `docs/architecture/`, `-v2` Tale diagrams, close-out ([step 10](10-retrospective.md)).

## Changes
- Contract delta to frame (the brief's "Public API delta"):
  - 7 CQRS contracts move to the `SolTechnology.Core` assembly, forwarded from CQRS;
  - NEW `Tale<,,>` and `ITaleRunner`;
  - REMOVED `TaleHandler<,,>`, which is breaking and ships as 2.1.0 by owner decision;
  - `AddSolTale` registers the runner and the query/command adapters, and throws on a result mismatch;
  - `<Version>` goes from `2.0.0` to `2.1.0`; the package count stays 20.
- No persisted-contract change: `TaleInstance`, `ITaleRepository` and the stored JSON are untouched. `HandlerTypeName` keeps the tale's short type name. The DreamTravel `SaveCity` namespace change affects direct runs only.
- Cross-feature and consumer risks to frame:
  - partial 2.0/2.1 upgrades: `NU1605`, plus the new `CS0433` duplicate-contract case, which `SOLCORE001` (majors only) misses; decide whether `SOLCORE001` should compare minor versions;
  - a hand-written handler and a tale adapter for the same request (last registration wins);
  - two tales whose input is the same query or command: both get an adapter and the last registered serves `IMediator`. `docs/Tale.md` shows this today: `ProcessOrderTale` and the interactive `OrderProcessingTale` both read `OrderInput : IQuery<OrderOutput>`. Step 07 documents the decision;
  - an assembly whose only handlers are tales loses FluentValidation unless it is still passed to `AddSolCQRS(o => o.Register…FromAssembly(…))`;
  - the `AddSolTale` mismatch exception at host start, for consumers whose tale inputs implement `IQuery<X>` with a different `X`;
  - the logger category change from the injected logger to `ILoggerFactory.CreateLogger(tale.GetType())` (D5);
  - the release order against the in-progress org transfer (Q10: tag first);
  - the shared name `Tale` across three arities: the brief's "Name lookup with `Tale<,,>`" analysis, its residual risks (consumer types or aliases named `Tale`, bare `Tale` binding to the namespace, IntelliSense and error-message confusion), and whether D12–D14 are enough.
- Applicable checklists (premortem skill §4):
  - `.github/skills/premortem/references/story.md`: `SolTechnology.Core.Tale`;
  - `.github/skills/premortem/references/cqrs.md`: contract move, forwards, mediator dispatch;
  - `.github/skills/premortem/references/di.md`: `ModuleInstaller.cs` changes;
  - `.github/skills/premortem/references/build-and-nuget.md`: `Directory.Build.props`, lockstep, package validation;
  - `.github/skills/premortem/references/ci-docs-and-samples.md`: README/docs snippets, DreamTravel, the publish workflow guards.

## Acceptance criteria
- [x] The premortem output follows the skill's Output format and ends with a Go / Go-with-mitigations / No-Go decision.
- [x] The brief frontmatter `premortem:` is set to `go (date)`, `go-with-mitigations (date)` or `no-go (date)`.
- [x] Each required mitigation is added to the matching step's Changes or Acceptance criteria before that step starts.

## Open questions
- none

## Premortem

Run 2026-12-03 by a fresh session that did not author the plan, against the code at `1a78b8d3`
and the steps as reviewed. Stories were written before the checklists; the checklist sweep added
rows 5, 9 (cancellation test only), 12 and 13 and confirmed the defended rows.

### Premortem — Tale Runner and CQRS Tales (2.1.0)

#### Frame

- **Modules touched**: `SolTechnology.Core` (7 contracts moved in), `SolTechnology.Core.CQRS` (type forwards only), `SolTechnology.Core.Tale` (`Tale<,,>`, `ITaleRunner`, adapters, `AddSolTale`, `TaleHandler` removed), `src/Directory.Build.props` (`<Version>`), DreamTravel sample, public docs and AI guidance.
- **API delta**: added `Tale<TInput, TContext, TOutput>`, `ITaleRunner`, the 7 contracts in the `SolTechnology.Core` assembly; removed `TaleHandler<,,>` (constructor, `Context`, `Handle` ×2); changed `TaleManager.StartStory` / `ResumeStory` constraints and `AddSolTale` behaviour (registers the runner and adapters, throws on a result mismatch). Persisted contract unchanged: `HandlerTypeName` is still the short type name (`TaleStatePersistence.cs:61`, `TaleManager.Pipeline.cs:90`) and chapter keys are version-free full names (`ChapterTypeName.cs:9-23`).
- **Semver impact**: MAJOR by the diff (public type removed, new start-time throws); shipped as MINOR `2.1.0` by the recorded owner decision Q2. Not reopened; scored as an accepted risk (row 8).
- **Consumers in workspace**: DreamTravel `DreamTravel.Queries` (`CalculateBestPathTale`, `ModuleInstaller.cs:13-15`, `AddSolCQRS` before `AddSolTale`), `DreamTravel.DomainServices` (`CityDomainService.cs:61-65`, `ModuleInstaller.cs:27`), `DreamTravel.Workflows` (`SampleOrderWorkflowTale`), `DreamTravel.Worker` (`SaveCitySearchJob.cs:13` → `CityDomainService.Save`), `SolTechnology.Core.Hangfire` (references CQRS; persists only `IEvent` jobs, `HangfireEventPublisher.cs:33`). External: CQRS 4072 and Tale 201 downloads (`nuget-stats.json`); most Tale users come from 1.x `Story`.

#### Imagined Failure

A week after 2.1.0, a consumer reports that their order-approval check stopped running in
production: their hand-written `IQueryHandler<GetOrderQuery, OrderDto>` wrapped an
`OrderTale : Tale<GetOrderQuery, …, OrderDto>` with an authorization check, and because
`AddSolTale` ran after `AddSolCQRS`, the new tale adapter was registered last and silently became
the handler `IMediator` resolves. A second issue reports that `mediator.Send(new OrderInput())`
now returns `TalePausedError`: following `docs/Tale.md`, they had both `ProcessOrderTale` and the
interactive `OrderProcessingTale` on `OrderInput`, and the interactive one was scanned last. A
third team, upgrading `SolTechnology.Core.Tale` alone through a per-package Dependabot PR, gets
`CS0433` in one project and, in another, a runtime "No handler is registered" for a query whose
tale is right there.

#### Scenarios

| # | Story (what + mechanism) | Trigger (file:line) | Blast radius | Sev | Lik | Existing control | Mitigation → step |
|---|---|---|---|---|---|---|---|
| 1 | A hand-written handler that wraps a tale for the same request (authorization, caching, mapping) is silently replaced by the tale adapter. Mechanism: both register `IQueryHandler<Q,R>` via `TryAddEnumerable` (different implementation types, so both stay) and the mediator's `GetService` returns the last one. Assumption that failed: "nobody handles a tale's input by hand". | CQRS `ModuleInstaller.cs:97`; `RequestDispatcherCache.cs:58-59`; step 03 D7 `TryAddEnumerable` | public NuGet consumers | H | M | none — gap (brief Scope defers duplicate detection to this gate) | M1: adapter skipped when a non-adapter registration exists; hand-written wins in both call orders → step 03; docs → 07, 08; CHANGELOG → 09 |
| 2 | Two tales read the same query; the one scanned last (metadata order of `GetExportedTypes`) answers `IMediator`. The official docs do exactly this: `ProcessOrderTale` and interactive `OrderProcessingTale` both read `OrderInput : IQuery<OrderOutput>`, so `Send` can hit the interactive tale and return `TalePausedError`, or run the wrong business flow. | `docs/Tale.md:60,78-80,135-136`; Tale `ModuleInstaller.cs:61-73` | public consumers copying docs | H | M | none — gap | M1: `AddSolTale` throws naming both tales → step 03; docs sentence and example note → 07 |
| 3 | Validation silently stops. In 2.0 a tale-only assembly had to be in `RegisterQueriesFromAssembly` to register the tale-as-handler; in 2.1 `AddSolTale` registers the handler, so that call looks redundant and is removed (or never written by new users). `AddValidatorsFromAssembly` runs only for those assemblies, so `FluentValidationPipelineBehavior` finds no validator and invalid input reaches chapters. | CQRS `ModuleInstaller.cs:66-77`; step 07 `docs/Tale.md` "Run a tale through `IMediator`" | public consumers | H | M | partial: step 03 test `Send_InvalidQuery_FailsValidation…` (repo only); step 07 lead mentions validators | M3: explicit registration snippet + sentence, migration item, run-for-real check → 07; Guide rule → 08 |
| 4 | Concurrent runs on one `TaleRunner` cross-talk. Today's run body keeps `_engine` and `Context` as instance fields (`TaleHandler.cs:59-61`, `TaleHandler.Run.cs:36-37`) and `SafePersistTerminalState` reads `_engine` (`:90-99`). Moved "as the body" into `TaleRunner`, two parallel `Run` calls on one runner (`Task.WhenAll` over `CityDomainService.Save`, a runner captured by a long-lived service) persist each other's terminal state. D1 makes the tale stateless; nothing says the same of the runner. | step 02 Changes "holds the body of today's `TaleHandler.Run.cs`" | sample apps, public consumers | H | M | none — gap (step 02 tests sequential reuse only) | M2: runner keeps no per-run fields + concurrency test → 02 |
| 5 | A hosted service or other singleton injects `ITaleRunner` and a tale, as the new "Run a tale directly" section invites. The transient runner wraps the root provider (D3), so chapters resolve scoped services (a `DbContext`) from the root: captive, shared across runs, concurrency exceptions in production; Development throws under `ValidateScopes`. | `TaleEngine.cs:102`; step 02 D3 test `Resolve_RunnerFromRootWithValidateScopes_Succeeds` | public consumers (worker services) | M | M | ASP.NET Core Development `ValidateScopes`; same hazard existed with `TaleHandler(IServiceProvider)` | M4: `ITaleRunner` XML remarks → 02; docs sentence → 07; Guide → 08 |
| 6 | Partial upgrade fails to build. A per-package Dependabot PR moves any one package that pulls `SolTechnology.Core` 2.1 next to a direct `SolTechnology.Core.CQRS` 2.0; both assemblies define `SolTechnology.Core.CQRS.IQuery<T>` and consumer code fails with `CS0433`. `SOLCORE001` stays silent (majors only). | `src/SolTechnology.Core.Lockstep.targets:10-17`; CQRS csproj `ProjectReference` to Core (dependency floor 2.1.0 after the bump) | public consumers | M | H | `CS0433` names both assemblies and versions; step 07/09 planned text on upgrading together | M6: Dependabot/Renovate grouping sentence → 07; SOLCORE001 minor-aware check deferred → 10 follow-up (accepted) |
| 7 | Partial upgrade fails only at run time. Project A references CQRS 2.0 and declares `GetOrderQuery : IQuery<X>`; host project B references A and Tale 2.1 and holds the tale. B never names a contract, so no `CS0433`; at run time A's `IQuery<X>` comes from the CQRS 2.0 assembly, the adapter check compares against Core's `typeof(IQuery<>)`, registers nothing, and the first `Send` throws `MissingHandler` with a misleading "register its assembly" hint. | step 03 `TaleMediatorAdapters.Register`; `RequestDispatcherCache.cs:61-71` | public consumers | M | L | none — gap | M5: mixed-version guard throws at start naming the old assembly → 03; docs → 07; CHANGELOG → 09 |
| 8 | Breaking change in a MINOR. Floating ranges (`2.*`) or bots that auto-merge minor updates move Tale 2.0 users to 2.1 and their build breaks (`TaleHandler` gone), and hosts whose tale input is an `IQuery<X>` with another `X` now fail at start. | `src/Directory.Build.props:5`; step 03 mismatch throw | Tale 2.0 consumers (published one day) | M | L | owner decision Q2; CHANGELOG `### Breaking` and migration section (steps 07, 09) | accepted (owner decision) + M6 recipe for wrapped tales with a different output → 07 |
| 9 | Cancellation lost at the new boundary: an adapter that does not pass `cancellationToken` to `runner.Run` keeps chapters running after the HTTP request is aborted. | step 03 D8 adapters | public consumers | M | L | none for adapters (CQRS `MediatorTests` cover hand-written handlers only) | `Send_CancelledToken_ReachesTheTaleChapter` → 03 |
| 10 | 1.x `Story` users, the main Tale audience, follow `docs/migration-2.0.md:38` ("`StoryHandler` is `TaleHandler`") and land on 2.1, where `TaleHandler` does not exist. | `docs/migration-2.0.md:38` | public consumers from 1.x | L | H | step 07 intro "the last section covers 2.0 → 2.1" | M6: row points to `Tale<,,>` → 07 |
| 11 | In-flight interactive tales fail to resume after a 2.0 → 2.1 deploy. | `TaleStatePersistence.cs:61`, `ChapterTypeName.cs`, `TaleManager.Pipeline.cs:38-40` | public consumers with stored tales | H | L | defended: short `HandlerTypeName`, version-free chapter keys and `Tell()` unchanged; `PauseResumeIntegrationTests`, step 02 runs the existing suite unchanged | none |
| 12 | Stored Hangfire jobs fail to deserialize because a moved type changed assembly-qualified name. | `HangfireEventPublisher.cs:33,47` | Hangfire consumers | H | L | defended: jobs carry only `IEvent`, which stays in CQRS (D6); type forwards resolve old names | none |
| 13 | A dropped forward breaks binaries compiled against CQRS 2.0 (`TypeLoadException`). | step 01 `TypeForwards.cs` | public consumers | H | L | defended: step 01 `TypeForwardTests`, package validation, manual binary check | none |
| 14 | The shared name `Tale` binds wrongly (consumer type or alias named `Tale` with arity 1–3, bare `Tale` in a `cref`). | brief "Name lookup with `Tale<,,>`" | public consumers | L | L | D12 `TaleNameBindingTests`, D14 grep, build with `TreatWarningsAsErrors` (bad `cref` fails) | accepted (residual, already true for arities 1–2) |
| 15 | The tag is pushed after the org transfer; the Trusted Publishing policy no longer matches and publish fails. | `publishPackages.yml:72-80,192-199`; Q10 | release | M | L | step 09 pre-tag owner checks; tag/version guard; `--skip-duplicate` makes a re-run safe | none |
| 16 | Log category or Chronicle name changes break consumer log filters. | step 02 D5 | public consumers | L | L | `CreateLogger(Type)` yields the same category as `ILogger<TTale>`; log templates and the scope key stay; DreamTravel change recorded in step 05 | accepted |

#### Top 3 Risks

1. #1 — a security- or cache-wrapping handler is silently bypassed; nothing fails, so nobody notices.
2. #4 — a lift-and-shift of the run body keeps per-run fields on the runner, and parallel runs persist each other's state.
3. #3 — validators silently stop for tale-only assemblies once `RegisterQueriesFromAssembly` looks redundant.

#### Required Mitigations Before Merge

- **M1** (scenarios 1, 2) — step 03: one handler per request decided at registration. Same closed adapter: no-op. Adapter of another tale: throw naming both tales. Any other non-keyed registration: skip the adapter (hand-written handler wins, also when `AddSolCQRS` runs later). Tests `Register_TwoTalesReadTheSameQuery_ThrowsNamingBothTales`, `Register_HandWrittenHandlerRegisteredFirst_SkipsAdapter_AndHandWrittenHandlerServes`, `Register_HandWrittenHandlerRegisteredAfter_HandWrittenHandlerServes`, `Register_KeyedHandlerForTheSameQuery_DoesNotThrow_AndAddsAdapter` in `tests/SolTechnology.Core.Tale.Tests/Adapters/MediatorTaleTests.cs`. Docs sentence and the `OrderProcessingTale` note → step 07; Guide rule → step 08; CHANGELOG `### Breaking` line → step 09; architecture → step 10.
- **M2** (scenario 4) — step 02: `TaleRunner`'s only field is `IServiceProvider`; engine and context are locals; test `Run_SameRunnerAndTaleConcurrently_KeepsRunsIsolated` in `TaleRunnerTests`.
- **M3** (scenario 3) — step 07: `docs/Tale.md` shows `AddSolCQRS(o => o.RegisterQueriesFromAssembly(…))` next to `AddSolTale`, states that validators come only from there, migration item 3 says so, and the snippets run for real out of tree with a validation failure checked; step 08 Guide rule.
- **M4** (scenario 5) — step 02 `ITaleRunner` XML remarks; step 07 one sentence in "Run a tale directly"; step 08 Guide rule: singletons and hosted services resolve the runner and the tale from a new scope.
- **M5** (scenario 7) — step 03: mixed-version guard in `TaleMediatorAdapters.Register` and test `Register_InputImplementsContractFromAnotherAssembly_ThrowsUpgradeTogether`; step 07 migration item 1; step 09 CHANGELOG line.
- **M6** (scenarios 6, 8, 10) — step 07 migration guide: Dependabot/Renovate grouping sentence; the recipe for a wrapped tale whose output differs; the `StoryHandler` row points to `Tale<TInput, TContext, TOutput>`.
- Scenario 9 — step 03 test `Send_CancelledToken_ReachesTheTaleChapter` (query and void-command adapters).
- Step 10 follow-ups updated: duplicate detection narrowed to the remaining CQRS-only case; `SOLCORE001` minor check deferred with the "new target name" requirement.

#### Accepted Risks

- #6 (`SOLCORE001` stays major-only in 2.1) — `CS0433` already fails the build and names both versions, M5 covers the run-time-only path, and the migration guide covers grouping. A changed check body under the same target name can be shadowed by an older package's copy (MSBuild keeps the last imported definition), so it needs a new target name and its own test; follow-up in step 10.
- #8 (breaking in a MINOR, start-time mismatch throw) — owner decisions Q2 and design point 3; documented under `### Breaking` and in the migration guide.
- #14 (residual name-binding cases) — already true for `Tale<TOutput>` and `Tale<TContext, TOutput>` in 2.0; pinned by D12.
- #16 (log category) — no observable change for tales that injected `ILogger<TTale>`.
- Two hand-written handlers for one request remain last-registered-wins: a `SolTechnology.Core.CQRS` behaviour this feature does not change; follow-up in step 10.

#### Decision

**Go with mitigations** — no H scenario lacks a plausible mitigation and no owner decision is reopened; M1–M6 and the cancellation test are folded into steps 02, 03, 07, 08, 09 and 10.

## Deviations
