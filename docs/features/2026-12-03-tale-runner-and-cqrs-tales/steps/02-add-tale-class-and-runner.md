---
spec: 2026-12-03-tale-runner-and-cqrs-tales
step: 02
status: to-do
---

# Step 02: Add `Tale<,,>` and `ITaleRunner`; `TaleHandler` becomes a temporary shim

## Summary
Introduce the story-only tale class `Tale<TInput, TContext, TOutput>` (owner's name, an arity
overload next to the plan types `Tale<TContext, TOutput>` and `Tale<TOutput>`, with a test that pins
the name binding) and the runner that executes it, move the run logic from
`TaleHandler` into the runner, and point `TaleManager`, the HTTP invoker, the builder and the
`AddSolTale` scan at the new base class. `TaleHandler` survives this step as a thin subclass of
`Tale<,,>` whose `Handle` delegates to the runner, so the unchanged existing test suite proves the
move preserves behaviour. Step 06 deletes the shim.

## Affected components
- `src/SolTechnology.Core.Tale/TalePlan.cs` — NEW (by `git mv` of today's `Tale.cs`, in its own commit; decision D13) — `Tale<TContext, TOutput>` and `Tale<TOutput>` unchanged except XML wording (D14).
- `src/SolTechnology.Core.Tale/Tale.cs` — NEW (after the move) — `public abstract class Tale<TInput, TContext, TOutput>`.
- `src/SolTechnology.Core.Tale/Orchestration/TaleStep.cs` — EDIT — XML (lines 4-6): "A Tale is a plan" becomes "A plan (`Tale{TOutput}`) is…" (D14).
- `src/SolTechnology.Core.Tale/Orchestration/TaleStepInterpreter.cs` — EDIT — XML (line 4) says "the plan (`Tale{TOutput}`)" (D14).
- `tests/SolTechnology.Core.Tale.Tests/TaleNameBindingTests.cs` — NEW — name-binding tests below (D12).
- `tests/SolTechnology.Core.Tale.Tests/NameBinding/NameBindingFixtures.cs` — NEW — public `XInput`, `XContext`, `XOutput`, `XChapter` and `XTale`, top-level types in namespace `SolTechnology.Core.Tale.Tests.NameBinding`.
- `tests/SolTechnology.Core.Tale.Tests/NameBinding/Tale/TaleInTaleNamespace.cs` — NEW — a fixture tale in namespace `SolTechnology.Core.Tale.Tests.NameBinding.Tale`.
- `src/SolTechnology.Core.Tale/TaleRunner.cs` — NEW — `public interface ITaleRunner` and `internal sealed class TaleRunner` in one file (Guide §1).
- `src/SolTechnology.Core.Tale/TaleHandler.cs` — EDIT — derives from `Tale<,,>`; keeps its constructor, `Context` and both `Handle` overloads, which delegate to `TaleRunner`; `Tell` / `Open` move to `Tale<,,>`.
- `src/SolTechnology.Core.Tale/TaleHandler.Run.cs` — DELETE — its logic moves into `TaleRunner`.
- `src/SolTechnology.Core.Tale/Orchestration/TaleManager.cs` — EDIT — constraints `where THandler : Tale<TInput, TContext, TOutput>` (lines 38, 61).
- `src/SolTechnology.Core.Tale/Orchestration/TaleManager.Pipeline.cs` — EDIT — constraint (line 18); `handler.Run(…)` (line 39) becomes the internal `TaleRunner.Run(tale, context, userInput, run, ct)` with a runner over `scope.ServiceProvider`.
- `src/SolTechnology.Core.Tale/Api/TaleManagerInvoker.cs` — EDIT — `TryGetGenericArgs` compares `GetGenericTypeDefinition() == typeof(Tale<,,>)` instead of the name `"TaleHandler`3"` (line 22).
- `src/SolTechnology.Core.Tale/Builder/TaleBuilder.cs` — EDIT — `InheritsFromOpenGeneric(typeof(THandler), typeof(Tale<,,>))` (line 14).
- `src/SolTechnology.Core.Tale/ModuleInstaller.cs` — EDIT — scan `typeof(Tale<,,>)` (line 68); `services.TryAddTransient<ITaleRunner, TaleRunner>()` in the `existingRegistry is null` block; XML `<remarks>` lists the runner.
- `src/SolTechnology.Core.Tale/SolTechnology.Core.Tale.csproj` — EDIT — `<InternalsVisibleTo Include="SolTechnology.Core.Tale.Tests" />` in an `ItemGroup` (as in `SolTechnology.Core.Cache.csproj:23`; decision D9).
- `tests/SolTechnology.Core.Tale.Tests/TaleRunnerTests.cs` — NEW — tests below.

## Changes
- `Tale<,,>` (decision D1):
  - constraints as `TaleHandler` (`TInput : class`, `TContext : Context<TInput, TOutput>, new()`, `TOutput : class, new()`);
  - no explicit constructor, no fields, no `Context`, no `Handle`;
  - `protected abstract Tale<TOutput> Tell()` with the current XML docs, including the determinism `<remarks>`;
  - `Open<TChapter>()`, `Open(Action<TContext>)` and `Open(Func<TContext, Task<Result>>)` moved verbatim;
  - `internal Tale<TOutput> Plan() => Tell();` for the runner;
  - XML `<example>` blocks rewritten to the new shape (no constructor).
  - XML wording (D14): the class `<summary>` calls it "the tale"; `Tell()` "returns the plan, a `<see cref="Tale{TOutput}"/>`"; `Open` "returns the plan builder, a `<see cref="Tale{TContext,TOutput}"/>`". No bare `cref="Tale"`.
- `TalePlan.cs` XML (D14): the `Tale<TContext, TOutput>` summary "A fluent plan for a tale… A Tale describes the flow" becomes "The plan builder… The plan describes the flow; `ITaleRunner` executes it". The `Tale<TOutput>` summary "A sealed tale plan" becomes "The sealed plan that `Tell()` returns".
- `ITaleRunner` (decision D2): `Task<Result<TOutput>> Run<TInput, TContext, TOutput>(Tale<TInput, TContext, TOutput> tale, TInput input, CancellationToken cancellationToken = default)`, with the same constraints. XML docs state that every call is a fresh, non-persisted run and that interactive tales must start through `TaleManager`. Premortem M4 (step 00, scenario 5): the XML `<remarks>` also state that chapters resolve from the provider the runner was resolved from, so a singleton or hosted service must create a scope (`IServiceScopeFactory`) and resolve the runner and the tale from it, never inject `ITaleRunner` into the singleton.
- `TaleRunner(IServiceProvider services)` (decision D3, transient):
  - public `Run` builds `new TContext { Input = input }` and calls the internal overload with `TaleRunOptions.Direct`;
  - internal `Run(Tale<…> tale, TContext context, JsonElement? resumeInput, TaleRunOptions run, CancellationToken ct, ILogger? logger = null)` holds the body of today's `TaleHandler.Run.cs` (Chronicle step, repository, options and clock resolution, `TaleEngine`, log scope, catch blocks, terminal save);
  - `GetType()` becomes `tale.GetType()`, and `Tell()` becomes `tale.Plan()`;
  - the logger is `logger ?? ILoggerFactory.CreateLogger(tale.GetType())`, or `NullLogger.Instance` without a factory (decision D5);
  - the log scope key `TaleHandler` and every log template stay unchanged.
  - Premortem M2 (step 00, scenario 4): `TaleRunner` holds no per-run state. Its only field is the injected `IServiceProvider`. Today's `TaleHandler` fields `_engine` and `Context` become locals of the internal `Run`, and `SafePersistTerminalState` takes the engine, the context and the logger as parameters. A lift-and-shift that keeps them as fields lets two concurrent runs on one runner (for example `Task.WhenAll` over `CityDomainService.Save`, or one runner captured by a long-lived service) persist each other's terminal state.
- `TaleHandler` shim: `TaleHandler<…> : Tale<…>`. It keeps `protected TaleHandler(IServiceProvider, ILogger)`, `public TContext Context { get; internal set; }` and both `Handle` overloads. `Handle` sets `Context = new TContext { Input = input }` and returns `new TaleRunner(_serviceProvider).Run(this, Context, resumeInput, TaleRunOptions.Direct, ct, _logger)`. Mark the class XML `<remarks>` "Temporary; removed by the 2.1 release".
- `TaleManager`: the tale is still created with `ActivatorUtilities.CreateInstance<THandler>(scope.ServiceProvider)`. When `THandler` is a shim, it is run through the same internal runner overload, not through `Handle`, so persisted runs behave as before.
- `ModuleInstaller.cs` is a premortem trigger (CLAUDE.md §4); step 00 covers it.

## Acceptance criteria
- [ ] `dotnet build SolTechnology.Core.slnx --no-incremental` succeeds with no new warning.
- [ ] `dotnet test tests/SolTechnology.Core.Tale.Tests` passes with every pre-existing test unchanged (no pre-existing test file edited; only the new files above are added).
- [ ] New tests in `TaleRunnerTests` (NUnit, FluentAssertions, AAA, `Method_Scenario_ExpectedOutcome`; the test tales derive from `Tale<,,>` and have no framework constructor):
  - `Run_TaleWithoutFrameworkConstructor_RunsChaptersAndReturnsOutput`: container with `AddLogging()` and `AddSolTale(assemblies: …)`; `ITaleRunner` from a scope; `Run(new XTale(), input)` succeeds.
  - `Run_SameTaleInstanceTwice_ReturnsEachRunsOwnOutput`: the tale is stateless and reusable.
  - `Run_SameRunnerAndTaleConcurrently_KeepsRunsIsolated` (premortem M2): one runner and one tale instance, `Task.WhenAll` over at least 10 runs with distinct inputs, a chapter that yields (`await Task.Yield()`) before writing the output; every result carries its own input's value.
  - `StartStory_Tale_ResolvesChaptersFromTheManagerScope`: a chapter's scoped dependency differs between two `StartStory` calls.
  - `Resolve_RunnerFromRootWithValidateScopes_Succeeds`: `BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true })` and `GetRequiredService<ITaleRunner>()` from the root succeed (pins D3). Do not set `ValidateOnBuild`: `AddSolTale` over the test assembly registers public chapters whose dependencies these tests do not register (`ChronicleCancellingChapter`, `SyncThrowingInteractiveChapter`, `ScopeProbeChapter`, `LongRunningChapter`), so validation on build throws before the test runs.
  - `Run_Tale_LogsUnderTheTalesCategory`: the engine's "Tale [X] processing..." entry uses category `typeof(XTale).FullName` (pins D5; use the existing `RecordingLoggerProvider`). `XTale` must be a top-level type: a nested type's `FullName` has `+` where the logger category has `.`.
- [ ] `TaleControllerTests` pass unchanged (the HTTP invoker resolves `Tale<,,>` generic arguments).
- [ ] `TaleNameBindingTests` (D12) passes. The fixtures compile only if the name binding in the brief's "Name lookup with `Tale<,,>`" holds; each fixture tale is `XTale : Tale<XInput, XContext, XOutput>` with `protected override Tale<XOutput> Tell() => Open<XChapter>().Read<XChapter>().Finale(ctx => ctx.Output);`.
  - `Tell_InTaleSubclass_ReturnsThePlanType`: `typeof(XTale).GetMethod("Tell", BindingFlags.NonPublic | BindingFlags.Instance)!.ReturnType` is `typeof(Tale<XOutput>)`, and `typeof(XTale).BaseType` is `typeof(Tale<XInput, XContext, XOutput>)`.
  - `Open_InTaleSubclass_ReturnsThePlanBuilderType`: the base type's `Open<TChapter>` return type is `typeof(Tale<XContext, XOutput>)`. Select it with `GetMethods(BindingFlags.NonPublic | BindingFlags.Instance).Single(m => m.Name == "Open" && m.IsGenericMethodDefinition)`; `GetMethod("Open", …)` throws `AmbiguousMatchException` across the three overloads.
  - `[TestCaseSource]` over both fixtures, `NameBinding.XTale` (plain namespace) and `NameBinding.Tale.TaleInTaleNamespace` (a namespace segment named `Tale`), with `Run_TaleSubclass_RunsThroughTheRunner`: both run through `ITaleRunner` and return their output.
- [ ] `grep -rnE 'cref="Tale"|nameof\(Tale\)' src/SolTechnology.Core.Tale` returns nothing (D14).
- [ ] `git log --follow src/SolTechnology.Core.Tale/TalePlan.cs` shows the history of today's `Tale.cs` (D13).

## Open questions
- none

## Deviations
