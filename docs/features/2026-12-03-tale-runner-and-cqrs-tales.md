---
status: planned
created: 2026-12-03
completed:
review: done (2026-12-03)
premortem: go-with-mitigations (2026-12-03)
---

# Tale Runner and CQRS Tales

> Historical delivery record. It may not describe the current system.

## Goal

Ship `2.1.0` so that:

1. A tale only tells its story. It derives from one abstract base class, takes only its own
   dependencies, and has no framework constructor parameter:
   `public class CalculateBestPathTale(ILogger<CalculateBestPathTale> logger) : Tale<CalculateBestPathQuery, CalculateBestPathContext, CalculateBestPathResult>`.
2. Running a tale is the job of `ITaleRunner`, which `AddSolTale` registers. It resolves chapters,
   the repository, options and the clock. `TaleManager` runs through it. A tale has no `Handle`.
3. A tale whose input is a query or command serves `IMediator` without any hand-written
   `IQueryHandler` / `ICommandHandler`. `AddSolTale` registers an internal adapter and fails at
   registration when the query's result type is not the tale's output. `SolTechnology.Core.Tale`
   still does not reference `SolTechnology.Core.CQRS`.

Names (Q3, owner 2026-12-03): the tale class is `Tale<TInput, TContext, TOutput>` and the runner is
`ITaleRunner.Run(tale, input, ct)`. The tale class shares the name `Tale` with the existing plan
types `Tale<TContext, TOutput>` (builder) and `Tale<TOutput>` (sealed plan) and differs only in
arity; see "Name lookup with `Tale<,,>`" (D12–D14).

## Context

### Smell 1 — the container leaks into every tale

- `TaleHandler<TInput, TContext, TOutput>` has one constructor,
  `protected TaleHandler(IServiceProvider serviceProvider, ILogger logger)`
  (`src/SolTechnology.Core.Tale/TaleHandler.cs:68`). It also carries per-run state: a public
  `Context` property and a private `_engine` field (`TaleHandler.cs:59-61`).
- The provider is used only by the framework:
  - `TaleHandler.Run.cs:18`: `IChronicle`;
  - `TaleHandler.Run.cs:33-36`: `ITaleRepository`, `TaleOptions`, `TimeProvider`, then
    `new TaleEngine<…>(_serviceProvider, …)`;
  - `Orchestration/TaleEngine.cs:49-52`: `IServiceScopeFactory`, the internal `LeaseReadBackCheck`
    and `IChronicle`;
  - `Orchestration/TaleEngine.cs:102`: chapters by type (`serviceProvider.GetService(chapterType)`).
- Resolving chapters by type inside the framework is intended, as in MediatR. The smell is that the
  container shows up in every tale's signature, and every unit test needs one.
- Construction and run paths that must keep working:
  - plain DI: `AddSolTale` registers every scanned handler as transient
    (`ModuleInstaller.cs:64-74`); `IMediator` resolves it from the request scope;
  - `TaleManager`: `ActivatorUtilities.CreateInstance<THandler>(scope.ServiceProvider)` in a fresh
    scope per call, then the internal `handler.Run(context, …)`
    (`Orchestration/TaleManager.Pipeline.cs:23,37-39`); `TaleController` goes through `TaleManager`;
  - `TaleManagerInvoker.TryGetGenericArgs` finds the base type **by name**, `"TaleHandler`3"`
    (`Api/TaleManagerInvoker.cs:22`);
  - `TaleBuilder.ExposeOverHttp` checks `InheritsFromOpenGeneric(typeof(TaleHandler<,,>))`
    (`Builder/TaleBuilder.cs:14`);
  - a domain service that is itself a tale: `CityDomainService : TaleHandler<SaveCityInput, …>, ICityDomainService`
    calls its own `Handle` (`DreamTravel.DomainServices/CityDomain/CityDomainService.cs:59-65,128`).
- In-repo tales: `CalculateBestPathTale`, `SampleOrderWorkflowTale` and `CityDomainService` in
  DreamTravel, plus 45 test tale constructors in 13 files of `tests/SolTechnology.Core.Tale.Tests/`.
- Test-side construction (plan review 2026-12-03, still applies): 23 sites build a tale with
  `new XTale(sp, logger)` (`ErrorHandlingTests` 7, `TaleEngineTests` 9, `TaleHandlerTests` 7), and
  12 hand-built containers in 7 files never call `AddSolTale`. Sixteen assertions read
  `handler.Context` (`TaleCombinatorTests`, `ErrorHandlingTests`, `TaleHandlerTests`,
  `TaleEngineTests`). `SolTechnology.Core.Tale` has no `InternalsVisibleTo` yet; Cache, HTTP,
  Hangfire, Logging, MessageBus and SQL have one.

### Smell 2 — the CQRS handler interface is hand-written

- `SolTechnology.Core.Tale` references `SolTechnology.Core`, `.AUID` and `.Logging`.
  `SolTechnology.Core.CQRS` references `SolTechnology.Core` and `.Logging`, plus `FluentValidation`
  12.1.1, `FluentValidation.DependencyInjectionExtensions` 11.11.0 and two `Microsoft.Extensions.*`
  abstractions. The two packages are siblings. `SolTechnology.Core` declares no dependency at all.
- `TaleHandler.Handle(TInput, CancellationToken)` (`TaleHandler.cs:127-128`) matches
  `IQueryHandler<,>.Handle` by shape only. A tale serves the mediator only when its author also
  writes `IQueryHandler<TQuery, TResult>` (`CalculateBestPathTale.cs:12`).
- `AddSolCQRS` finds handlers only through `GetInterfaces()` (`src/SolTechnology.Core.CQRS/ModuleInstaller.cs`,
  `RegisterHandlers`). A forgotten interface surfaces at the first `Send` as
  `InvalidOperationException` (`Internal/RequestDispatcherCache.cs`, `MissingHandler`), and nothing
  ties `TOutput` to the query's `TResult`.
- The contracts a tale needs are `IQuery<T>`, `ICommand`, `ICommand<T>`, `IQueryHandler<,>`,
  `ICommandHandler<>`, `ICommandHandler<,>` and `Nothing`, one file each in `src/SolTechnology.Core.CQRS/`.
  They depend only on the BCL and `Result` / `Result<T>` from `SolTechnology.Core`.
  `ICommand : ICommand<Nothing>`, and `Nothing` is a struct.
- The mediator builds the handler interface with `typeof(IQueryHandler<,>).MakeGenericType(…)`
  (`Internal/Mediator.cs:14,21,28`) and caches dispatchers by `(requestType, handlerInterfaceType)`
  (`Internal/RequestDispatcherCache.cs:13`). Lookup is by runtime `Type` identity, so it does not
  matter which assembly defines the interfaces, provided there is exactly one definition.

### Release constraints

- `2.0.0` of all 20 packages was published today (tag `v2.0.0`, `7398d7b6`). This change removes
  public API (`TaleHandler<,,>`) and still ships as `2.1.0` by owner decision. That deviates from
  SemVer 2.0.0 §8, which requires a MAJOR bump for an incompatible change (see Owner decisions).
- `SOLCORE001` (`src/SolTechnology.Core.Lockstep.targets`) compares majors only, so a 2.0/2.1 mix
  does not warn. A partial upgrade still fails:
  - a direct 2.0.0 reference next to a 2.1.0 package that requires 2.1.0 is a NuGet downgrade,
    `NU1605`, which is an error by default (plan review 2026-12-03);
  - new with this design: `SolTechnology.Core` 2.1.0 (pulled in by any 2.1 package) next to a
    directly referenced `SolTechnology.Core.CQRS` 2.0.0 defines the moved contracts twice. Consumer
    code then fails with `CS0433` ("type exists in both"), and at run time the 2.0 mediator does not
    see the adapters' interfaces.
- `publishPackages.yml`: the package count stays 20, so the slnx and version guards need no change.
- Q10: `v2.1.0` is tagged from `AdrianStrugala/SolTechnology.Core` **before** the org transfer
  ([org transfer feature](2026-11-02-org-transfer-and-2-0-release.md), `in-progress`). The
  nuget.org Trusted Publishing policy (`docs/CICD.md` § `publish` job) still matches then.
  `AdrianStrugala` URLs stay; the transfer's repository-wide rewrite changes them later.
- `nuget-stats.json` (2026-11-29): `SolTechnology.Core.CQRS` has 4072 downloads,
  `SolTechnology.Core.Tale` 201.

### Alternatives considered

Smell 1:

| Option | Shape | Outcome |
|---|---|---|
| A1 | `TaleServices` facade passed to `protected TaleHandler(TaleServices, ILogger)` | Superseded by R. The framework parameter stays in every tale, and the tale is still the thing that runs. |
| A2 | `ITaleServices` interface | Rejected. A mock would have to re-implement type-based chapter resolution. |
| A3 | Logger-only constructor; the framework binds services after construction | Rejected. Plain DI resolution (`IMediator`, `ICityDomainService`) has no post-construction hook. |
| **R** | The tale only describes the story; `ITaleRunner` runs it | **Chosen by the owner.** Running needs no instance state on the tale, so the tale needs no framework constructor. |

Smell 2:

| Option | Shape | Outcome |
|---|---|---|
| B1 | New package `SolTechnology.Core.Tale.CQRS` with `QueryTale` / `CommandTale` | Rejected by the owner: no new package. |
| B2 | Tale references CQRS | Rejected. Every Tale consumer would get the mediator and FluentValidation. |
| B3 | CQRS discovers tales (CQRS → Tale, or a convention scan) | Rejected. The reference would pull the ASP.NET Core shared framework into CQRS; a convention scan is runtime magic. |
| **C** | Move the request and handler contracts into `SolTechnology.Core` (namespace unchanged, `[TypeForwardedTo]` from CQRS). `AddSolTale` registers internal adapters for tales whose input is a query or command. | **Chosen by the owner.** Tale reaches the contracts through `SolTechnology.Core`, which it already references; CQRS keeps source and binary compatibility. |

Trade-offs of C, recorded for the premortem:

- Upside: no new package and no new dependency edge, and a user can no longer forget the interface.
  The query/result mismatch fails at start (`AddSolTale`) instead of at the first `Send`. The void
  command (Q8) becomes possible, because the adapter maps `Result<TOutput>` to `Result`.
- Costs:
  - the contracts now live in the "zero-dependency `Result`" package, which widens its purpose;
  - the `CS0433` partial-upgrade hazard above;
  - a hand-written handler and a tale for the same request both register, and `GetService`
    returns the last one registered;
  - validators are still discovered only by `AddSolCQRS(o => o.Register…FromAssembly(…))`, so an
    assembly whose only handlers are tales must still be registered there for validation.

## Scope

In scope:

- `SolTechnology.Core`: the moved CQRS contracts (namespace `SolTechnology.Core.CQRS`) and the
  package description.
- `SolTechnology.Core.CQRS`: delete the moved files and add type forwards. No behaviour change.
- `SolTechnology.Core.Tale`:
  - `Tale<,,>`, `ITaleRunner`, and the CQRS adapters registered by `AddSolTale`, with the
    mismatch check;
  - `TaleManager`, `TaleManagerInvoker`, `TaleBuilder` and the scan target `Tale<,,>`;
  - remove `TaleHandler<,,>`, both of its constructors, `Handle` and `Context`;
  - `InternalsVisibleTo` for `SolTechnology.Core.Tale.Tests`.
- In-repo tales:
  - `tests/SolTechnology.Core.Tale.Tests`;
  - DreamTravel: `CalculateBestPathTale` and `SampleOrderWorkflowTale`, and `CityDomainService`
    split into `SaveCityTale` plus `ITaleRunner`; the dead `PerformanceTests` call site keeps
    compiling.
- Docs:
  - `docs/Tale.md`, `docs/CQRS.md`, `docs/Core.md` and `docs/theDesign.md`;
  - the README "Tale Code" section, showing the full, final class header;
  - a new "Upgrading from 2.0 to 2.1" section in `docs/migration-2.0.md`;
  - Coding Guide §3/§4 and the `command-query-event-tale` skill;
  - `-v2` of the two Tale diagrams in `docs/diagrams/`, through the `diagram` agent (step 10).
- Release: `CHANGELOG.md` `[2.1.0]` with a `### Breaking` heading, `<Version>2.1.0</Version>` in
  `src/Directory.Build.props`, and the `docs/CICD.md` § Versioning policy line.

Out of scope:

- A public container-free test helper (Q5, T2): follow-up.
- Renaming `TaleHandlerRegistry`, `ExposeOverHttp<THandler>`, `TaleManager.StartStory<THandler, …>`
  type parameters, the `/{handler}` routes, or the log scope key `TaleHandler` and the log placeholder
  `{TaleHandler}`. These are public names or log contracts the owner did not ask to change; they
  become a follow-up.
- Duplicate-handler detection (a hand-written handler plus a tale adapter, or two tales, for one
  request): framed for the premortem.
- Changing `SOLCORE001` to compare minor versions: framed for the premortem.
- Any change to `.github/workflows/*.yml`, and the tag and publish, which the owner runs per
  `docs/CICD.md`.

## Implementation plan

**Plan review 2026-12-03, first round (B1 design).** The reviewer added the test-side construction
inventory, the `NU1605` partial-upgrade risk, `--no-incremental` on warning checks, the
`docs/CICD.md` § Versioning policy line, icon timing, and two stale `tale-framework.md` statements
(lines 24-27 and 200). Everything except icon timing still applies and is carried into the steps
below; with no new package there is no icon.

**Owner redesign 2026-12-03.** Design R plus contract move C replaces A1/B1. The old steps 01–09
were deleted and rewritten.

**Plan review 2026-12-03, second round (design R).** No owner decision was reopened. Steps were
edited in place; none was split, merged or renumbered:

- step 05 also edits `DreamTravel/tests/Component/Trips/PerformanceTests.cs`, whose
  `_sut.Handle(…)` on `CalculateBestPathTale` would otherwise break the component test build;
- steps 02 and 03 drop `ValidateOnBuild` from their test containers, because `AddSolTale` over the
  test assembly registers public chapters whose dependencies those tests do not register;
- step 03 renames `TaleHandlerAdapters` to `TaleMediatorAdapters` (step 06's grep reserves
  `TaleHandler`), sends an `ICommand<Nothing>`-only input to the mismatch error, and skips open
  generic tales;
- step 04 corrects the `handler.Context` inventory (17 reads; `TaleEngineTests` has 7) and keeps
  `ThrowingConstructorTale`'s throwing constructor;
- step 06 also updates the Tale package `<Description>`; step 08 also updates Guide line 213;
- step 07 rewrites `docs/theDesign.md:597` and the pattern table, which 2.1 makes wrong, and
  states the duplicate-request behaviour;
- step 09 lists the start-time mismatch throw under `### Breaking`;
- step 10 also updates `core-result-and-errors.md`, creates `-v2` Tale diagrams through the
  `diagram` agent, and replaces the stale "2.0.0 is not published yet" sentence it already edits;
- step 00 frames two tales reading one request; `docs/Tale.md`'s own examples do this.

### Owner decisions (2026-12-03, verbatim where quoted)

| ID | Decision |
|---|---|
| Q1 / Q6 | No new package: "a nie może być jedno tale?" / "jakiej kurwa nowej paczki xd". One Tale base class; no `SolTechnology.Core.Tale.CQRS`, no `QueryTale` / `CommandTale`, no new icon. |
| Design | R ("Runner") instead of a `TaleServices` facade: (1) the user tale derives from one abstract base and has no framework constructor parameters; (2) running moves to a runner registered by `AddSolTale` (working name `ITaleRunner`), which `TaleManager` uses, and `Handle` leaves the tale; (3) the CQRS contracts move into the `SolTechnology.Core` assembly, keeping namespace `SolTechnology.Core.CQRS`, with `[TypeForwardedTo]` in CQRS; `AddSolTale` registers an internal adapter per query/command tale and fails fast on a result mismatch; (4) DreamTravel: split `SaveCityTale` out of `CityDomainService` and call it through the runner. |
| Q4 | "wywal całkiem": remove the old `IServiceProvider` constructor and `TaleHandler` as it is. No `[Obsolete]`, no `SOLCORE002`. This confirms the §2 deletion of `TaleHandler<,,>`. |
| Q2 / version | `2.1.0` even though the change is breaking. The owner's call: 2.0 was published today and nobody uses it yet. `CHANGELOG.md` states the break under `### Breaking`, and the migration guide gets an "Upgrading from 2.0" section. SemVer deviation accepted by the owner. This confirms the §2 `<Version>` bump. |
| Q5 | T1: no public container-free test helper in 2.1; it becomes a follow-up. |
| Q7 | Yes: the policy has scopes "new packages" and "new versions" (and no new id is needed now). |
| Q8 | In scope: an `ICommandHandler<TCommand>` adapter that returns a plain `Result`. |
| Q9 | Owner: "did not understand it; decide yourself (internal test plumbing), prefer InternalsVisibleTo". Planner decision D9. |
| Q10 | Tag `v2.1.0` before the org transfer, with `AdrianStrugala` URLs. |
| Q3 | "base=Tale, runner=ITaleRunner". The tale class is `Tale<TInput, TContext, TOutput>`, not the planner's `TaleBase`; the runner is `ITaleRunner` with `Run(tale, input, ct)`. |

**Q5 check under design R.** A tale is now built without a container, for example
`new CalculateBestPathTale(NullLogger<CalculateBestPathTale>.Instance)`. A test still cannot assert
anything about the story without a container: `Tell()` is protected, the plan's steps are internal
(`Tale.cs:47,128-129`), and the only public way to exercise a tale is `ITaleRunner`, which resolves
chapters by type from DI. So a `Tell()`-only test still needs a container in 2.1. Chapter tests
remain container-free.

### Decisions (planner)

| ID | Decision | Rationale |
|---|---|---|
| D1 | `public abstract class Tale<TInput, TContext, TOutput>` with the current constraints, an implicit protected parameterless constructor, `protected abstract Tale<TOutput> Tell()`, the three `Open` helpers moved from `TaleHandler`, and an internal accessor the runner uses to read the plan. No `Context`, no `Handle`, no instance state. | The tale only describes the story. A stateless tale is safe to reuse, even as a singleton. |
| D2 | `ITaleRunner.Run<TInput, TContext, TOutput>(Tale<TInput, TContext, TOutput> tale, TInput input, CancellationToken cancellationToken = default)` returns `Task<Result<TOutput>>`. The call site reads `taleRunner.Run(saveCityTale, input)`. | The owner's working shape `Run<TTale>(input)` cannot compile into `Result<TOutput>`: C# infers no type arguments from a constraint and has no partial inference. Passing the instance lets the compiler infer all three arguments from the derived tale. The alternative, `Run<TTale, TInput, TContext, TOutput>(input)` (as in `TaleManager.StartStory`), is rejected for readability. |
| D3 | `ITaleRunner` and its internal implementation `TaleRunner(IServiceProvider)` live in one file, `TaleRunner.cs` (Guide §1). The runner is registered **transient** with `TryAddTransient<ITaleRunner, TaleRunner>()`. | A transient runner wraps the provider of whoever resolves it (request scope, `TaleManager` scope), exactly like today's `IServiceProvider` injection. A scoped runner would throw under `ValidateScopes` when a singleton captures it. |
| D4 | The run logic of `TaleHandler.Run.cs` moves into `TaleRunner`. `TaleEngine`, `TaleStepInterpreter`, `ChapterReader` and the persistence types keep their signatures. `TaleManager` runs through an internal `TaleRunner.Run(tale, context, resumeInput, TaleRunOptions, ct)` overload. | Surgical: only the owner of the run moves. Persisted runs stay unchanged. |
| D5 | The engine logger is `ILoggerFactory.CreateLogger(tale.GetType())` (`NullLogger.Instance` without a factory). The log scope keeps the key `TaleHandler`; Chronicle keeps `Tale {Name}`. | This keeps today's category (`ILogger<TTale>`) and the existing log contracts (Guide §15, report-only). |
| D6 | `SolTechnology.Core` gets the folder `CQRS/` with the 7 moved files, namespace `SolTechnology.Core.CQRS`. `SolTechnology.Core.CQRS` gets `TypeForwards.cs` with one `[assembly: TypeForwardedTo(typeof(…))]` per moved type. `IEvent`, `IEventHandler<>`, `IMediator` and the rest stay in CQRS. | These are exactly the types an adapter needs. Events are not part of a tale. |
| D7 | `AddSolTale` registers, for each scanned tale `T : Tale<TInput, TContext, TOutput>` and each interface on `TInput`, with `TryAddEnumerable` (transient):<br>• `IQuery<X>` with `X == TOutput`: `IQueryHandler<TInput, TOutput>` → internal `TaleQueryHandler<T, TInput, TContext, TOutput>`;<br>• `ICommand<X>` with `X == TOutput`: `ICommandHandler<TInput, TOutput>` → `TaleCommandHandler<…>`;<br>• `ICommand` (that is, `ICommand<Nothing>`): `ICommandHandler<TInput>` → `TaleVoidCommandHandler<…>`, which maps the result to a plain `Result`;<br>• `IQuery<X>` or `ICommand<X>` with `X` not `TOutput` and not `Nothing`: throw `InvalidOperationException` naming the tale, `TInput`, `X` and `TOutput`. | Fail fast at start, as decided by the owner. `TryAddEnumerable` keeps repeated `AddSolTale` calls idempotent, as `AddSolCQRS` does. |
| D8 | The adapters take `(T tale, ITaleRunner runner)` and call `runner.Run(tale, request, cancellationToken)`. | The tale stays a plain transient service. The CQRS pipeline (validation, logging) wraps the adapter as it wraps any handler. |
| D9 (Q9) | Add `<InternalsVisibleTo Include="SolTechnology.Core.Tale.Tests" />` to the Tale csproj. Tests use the internal `TaleRunner` constructor and the internal context-taking `Run` overload to assert on the final context. | This replaces `handler.Context` and the 23 direct `new XTale(sp, …)` sites. Hand-built containers stay; `AddSolTale` would register the public `UnregisteredChapter` (`TaleEngineTests.cs:482`). Same pattern as Cache, HTTP and SQL. |
| D10 | The DreamTravel folder `CityDomain/SaveCityTale/` becomes `CityDomain/SaveCity/` (namespace `…CityDomain.SaveCity`) and gets `SaveCityTale.cs`. | A class `SaveCityTale` inside namespace `…SaveCityTale` would be shadowed by its namespace (`CS0118`). Guide §3 names the folder after the use case. Save runs are direct and never persisted, so the changed chapter type names touch no stored history. |
| D11 | Delivery is incremental. Step 02 keeps `TaleHandler` as a temporary subclass of `Tale<,,>` whose `Handle` delegates to the runner, so the existing tests prove the move behaviour-preserving. Step 06 deletes it after every caller has moved. | Every step builds and keeps the suite green. |
| D12 | Step 02 adds a compile-and-reflection test (`TaleNameBindingTests`) that pins the name binding analysed below. | Name binding is the one new risk of Q3. A test fails loudly if a later change (for example a nested type named `Tale`) breaks it. |
| D13 | `git mv src/SolTechnology.Core.Tale/Tale.cs src/SolTechnology.Core.Tale/TalePlan.cs` (plan types unchanged), in its own commit; then a NEW `Tale.cs` holds `Tale<TInput, TContext, TOutput>`. | The file named `Tale.cs` should hold the class users derive from. The separate commit keeps the history of the plan types as a rename. |
| D14 | Wording rule for XML docs and docs. "Tale" or "the tale class" means `Tale<TInput, TContext, TOutput>`; "the plan" means `Tale<TOutput>`, returned by `Tell()`; "the plan builder" means `Tale<TContext, TOutput>`, returned by `Open` / `Read`. Code formatting and `cref`s always spell the arity (`Tale{TOutput}`, `Tale{TContext,TOutput}`, `Tale{TInput,TContext,TOutput}`), never a bare `Tale`. | Three public types now share one name. A bare `Tale` in a `cref` or `nameof` binds to the namespace `SolTechnology.Core.Tale` (see below). |

### Name lookup with `Tale<,,>`

C# resolves a generic name by name **and** arity. `Tale`1`, `Tale`2` and `Tale`3` are three
distinct types in namespace `SolTechnology.Core.Tale`. The namespace already holds `Tale`1` and
`Tale`2` today, so having a type and a namespace both named `Tale` is not new. Namespace-or-type-name
lookup for `Tale<…>` with K type arguments (C# spec, "Namespace and type names") runs as follows:

1. **Type parameters** of the enclosing method or type. A user tale is non-generic. Inside
   `Tale<TInput, TContext, TOutput>` the type parameters are `TInput`, `TContext` and `TOutput`, and
   none is named `Tale`.
2. **Members of the enclosing type and its base classes.** Lookup searches for an accessible nested
   type `Tale` with K parameters. A base class is not a member of itself or of the derived class, and
   C# has no injected class name (unlike C++), so `Tale`3` contributes no member named `Tale`.
   Neither `Tale`3` nor `object` declares a nested `Tale`.
3. **Namespaces**, innermost outward, then `using` directives. A namespace matches only when K = 0,
   so the namespace `SolTechnology.Core.Tale` never captures `Tale<X>`. Lookup finds
   `SolTechnology.Core.Tale.Tale`1` for K = 1 and `Tale`2` for K = 2, inside the Tale assembly (the
   enclosing namespace) and in consumers (through `using SolTechnology.Core.Tale;`).

Hence, in `CalculateBestPathTale : Tale<CalculateBestPathQuery, CalculateBestPathContext, CalculateBestPathResult>`:

- `protected override Tale<CalculateBestPathResult> Tell()` binds to the plan `Tale<TOutput>`. The
  override matches the base's `protected abstract Tale<TOutput> Tell()` because the return types
  are identical after substitution.
- `Open<TChapter>()` returns the builder `Tale<TContext, TOutput>`. Its `.Read<…>()…Finale(…)`
  chain still compiles unchanged.
- The base list `: Tale<A, B, C>` binds to `Tale`3`.

The same holds inside `Tale<TInput, TContext, TOutput>` itself. A consumer namespace with a `Tale`
segment (for example `MyApp.Tale.Orders`) does not capture `Tale<X>`, because K > 0.

Residual risks, framed for the premortem:

- A consumer type or `using` alias named `Tale` with arity 1, 2 or 3 in the consumer's namespace
  chain shadows the imported type. This already applies to arities 1 and 2.
- A bare `Tale` (K = 0) in `nameof(Tale)` or `<see cref="Tale"/>` binds to the namespace (rule D14).
- Three `Tale` entries in IntelliSense, and compiler errors such as "cannot convert `Tale<X>` to
  `Tale<A, B, X>`", read worse than with distinct names.
- Reflection must compare `GetGenericTypeDefinition() == typeof(Tale<,,>)`, never a type name
  (step 02 changes `TaleManagerInvoker` accordingly).
- CA1724 (type name matches a namespace) is not enabled in this repository. The existing `Tale`1` and
  `Tale`2` already match the namespace without a warning.

### Public API delta (`2.1.0`)

| Package | Symbol | Change |
|---|---|---|
| `SolTechnology.Core` | `IQuery<T>`, `ICommand`, `ICommand<T>`, `IQueryHandler<,>`, `ICommandHandler<>`, `ICommandHandler<,>`, `Nothing` (namespace `SolTechnology.Core.CQRS`) | NEW here: moved from the CQRS assembly |
| `SolTechnology.Core.CQRS` | the same 7 types | Type-forwarded to `SolTechnology.Core`; source and binary compatible |
| `SolTechnology.Core.Tale` | `Tale<TInput, TContext, TOutput>` | NEW abstract class, the tale class users derive from (arity overload of the plan types `Tale<TOutput>` and `Tale<TContext, TOutput>`) |
| `SolTechnology.Core.Tale` | `ITaleRunner` | NEW interface; `AddSolTale` registers it transient |
| `SolTechnology.Core.Tale` | `TaleHandler<TInput, TContext, TOutput>` (constructor, `Context`, `Handle` ×2, `Tell`, `Open` ×3) | **REMOVED** (breaking; owner decision Q4) |
| `SolTechnology.Core.Tale` | `TaleManager.StartStory` / `ResumeStory` | Constraint `THandler : Tale<…>` (was `TaleHandler<…>`) |
| `SolTechnology.Core.Tale` | `AddSolTale` | Also registers `ITaleRunner` and the query/command adapters; throws on a result mismatch |

Target tale header, shown in the README "Tale Code" section:

```csharp
public class CalculateBestPathTale(ILogger<CalculateBestPathTale> logger)
    : Tale<CalculateBestPathQuery, CalculateBestPathContext, CalculateBestPathResult>
{
    protected override Tale<CalculateBestPathResult> Tell() => /* unchanged */;
}
```

### Open questions

None. Q3 was answered on 2026-12-03 (Owner decisions).

## Acceptance criteria

- [ ] `dotnet build SolTechnology.Core.slnx --no-incremental` succeeds with no new warning.
- [ ] `TaleNameBindingTests` (step 02) passes: `Tell()` in a `Tale<,,>` subclass returns `Tale<TOutput>`, `Open` returns `Tale<TContext, TOutput>`, also from a namespace with a `Tale` segment.
- [ ] `grep -rnE 'cref="Tale"|nameof\(Tale\)' src` returns nothing, and every edited doc follows the D14 wording.
- [ ] `grep -rn "TaleHandler<" --include=*.cs src tests sample-tale-code-apps` returns nothing.
- [ ] `grep -rnE "IServiceProvider (sp|serviceProvider)" --include=*.cs tests/SolTechnology.Core.Tale.Tests sample-tale-code-apps/DreamTravel/src/LogicLayer` returns no tale constructor.
- [ ] `CalculateBestPathTale` has exactly one constructor parameter (`ILogger<CalculateBestPathTale>`),
      derives from `Tale<,,>`, and implements no `IQueryHandler<,>`.
      `Trips/CalculateBestPathV1Tests` and `Trips/CalculateBestPathFeatureTest` pass.
- [ ] `IMediator.Send` reaches a query tale, a command tale and a void-command tale through the
      `AddSolTale` adapters, with FluentValidation applied. A query/result mismatch throws in
      `AddSolTale`.
- [ ] A consumer compiled against `SolTechnology.Core.CQRS` 2.0.0 runs unchanged against the 2.1.0
      `SolTechnology.Core` and `SolTechnology.Core.CQRS` assemblies (type forwards; step 01).
- [ ] Package validation against baseline `2.0.0` (`-p:EnablePackageValidation=true -p:PackageValidationBaselineVersion=2.0.0`)
      reports nothing for `SolTechnology.Core` and `SolTechnology.Core.CQRS`. For
      `SolTechnology.Core.Tale` it reports only the removals in "Public API delta".
- [ ] `pwsh ./.github/runTests.ps1` (after `dotnet build SolTechnology.Core.slnx`) and the six
      DreamTravel test projects of `publishPackages.yml` (`dreamtravel-tests`) pass.
- [ ] Packing every `src` project in the slnx yields 20 `.nupkg` files named `*.2.1.0.nupkg`.
- [ ] The README "Tale Code" section shows the full `CalculateBestPathTale` class header above.
      No doc shows `IServiceProvider` in a tale or a hand-written `IQueryHandler` on a tale.
- [ ] `CHANGELOG.md` has `## [2.1.0] - <release date>` with `### Breaking` first.
      `docs/migration-2.0.md` has "Upgrading from 2.0 to 2.1". `docs/CICD.md` § Versioning policy
      names `<Version>2.1.0</Version>`.

## Steps

| # | Title | File | Status |
|---|---|---|---|
| 00 | Run premortem | [`steps/00-run-premortem.md`](2026-12-03-tale-runner-and-cqrs-tales/steps/00-run-premortem.md) | done |
| 01 | Move the CQRS request and handler contracts into `SolTechnology.Core` | [`steps/01-move-cqrs-contracts-to-core.md`](2026-12-03-tale-runner-and-cqrs-tales/steps/01-move-cqrs-contracts-to-core.md) | to-do |
| 02 | Add `Tale<,,>` and `ITaleRunner`; `TaleHandler` becomes a temporary shim | [`steps/02-add-tale-class-and-runner.md`](2026-12-03-tale-runner-and-cqrs-tales/steps/02-add-tale-class-and-runner.md) | to-do |
| 03 | Register CQRS adapters for query and command tales | [`steps/03-register-cqrs-adapters.md`](2026-12-03-tale-runner-and-cqrs-tales/steps/03-register-cqrs-adapters.md) | to-do |
| 04 | Migrate core Tale tests to `Tale<,,>` and the runner | [`steps/04-migrate-core-tale-tests.md`](2026-12-03-tale-runner-and-cqrs-tales/steps/04-migrate-core-tale-tests.md) | to-do |
| 05 | Migrate DreamTravel tales | [`steps/05-migrate-dreamtravel-tales.md`](2026-12-03-tale-runner-and-cqrs-tales/steps/05-migrate-dreamtravel-tales.md) | to-do |
| 06 | Remove `TaleHandler` | [`steps/06-remove-tale-handler.md`](2026-12-03-tale-runner-and-cqrs-tales/steps/06-remove-tale-handler.md) | to-do |
| 07 | Update public documentation, README and migration guide | [`steps/07-update-public-docs.md`](2026-12-03-tale-runner-and-cqrs-tales/steps/07-update-public-docs.md) | to-do |
| 08 | Update AI guidance | [`steps/08-update-ai-guidance.md`](2026-12-03-tale-runner-and-cqrs-tales/steps/08-update-ai-guidance.md) | to-do |
| 09 | Bump to 2.1.0 and write the changelog | [`steps/09-release-2-1-0.md`](2026-12-03-tale-runner-and-cqrs-tales/steps/09-release-2-1-0.md) | to-do |
| 10 | Retrospective | [`steps/10-retrospective.md`](2026-12-03-tale-runner-and-cqrs-tales/steps/10-retrospective.md) | to-do |

## Completion summary

## Deviations

## Follow-ups
