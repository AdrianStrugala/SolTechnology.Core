---
spec: 2026-12-03-tale-runner-and-cqrs-tales
step: 04
status: to-do
---

# Step 04: Migrate core Tale tests to `Tale<,,>` and the runner

## Summary
Move every test tale in `tests/SolTechnology.Core.Tale.Tests` from `TaleHandler` to `Tale<,,>` and
every direct `Handle` call to the runner, so that no test depends on the shim and step 06 can delete
it. Test logic and assertions stay unchanged. Assertions that read `handler.Context` read the context
the test passes to the internal runner overload (decision D9).

## Affected components
Each file below is an EDIT. The counts are tale constructors, direct `new XTale(sp, …)` sites,
hand-built containers and `handler.Context` reads, from plan review 2026-12-03.

| File | What changes |
|---|---|
| `tests/SolTechnology.Core.Tale.Tests/AdvancedScenariosTests.cs` | 5 tales; containers at lines 31 and 531 (`TaleManager`) |
| `tests/SolTechnology.Core.Tale.Tests/ErrorHandlingTests.cs` | 6 tales; 7 direct sites; containers at lines 27, 93 and 149; `handler.Context` at line 167 |
| `tests/SolTechnology.Core.Tale.Tests/InteractiveChapterInvokerTests.cs` | 1 tale |
| `tests/SolTechnology.Core.Tale.Tests/PauseResumeIntegrationTests.cs` | 1 tale; container at line 30 |
| `tests/SolTechnology.Core.Tale.Tests/TaleChronicleFixtures.cs` | 3 tales |
| `tests/SolTechnology.Core.Tale.Tests/TaleChronicleTestBase.cs` | helper `Handle<THandler>` (lines 45-47): constraint `Tale<LifecycleInput, LifecycleContext, LifecycleOutput>`; body `Services.GetRequiredService<ITaleRunner>().Run(Services.GetRequiredService<THandler>(), input, token)`. The helper name stays. |
| `tests/SolTechnology.Core.Tale.Tests/TaleCombinatorTests.cs` | 9 tales; container at line 26 (`ActivatorUtilities` helper at line 50, whose result is then `Handle`d); `handler.Context` at lines 71, 109, 120 and 132 |
| `tests/SolTechnology.Core.Tale.Tests/TaleControllerTests.cs` | 2 tales; `ThrowingConstructorTale` (line 325) must keep a constructor that throws |
| `tests/SolTechnology.Core.Tale.Tests/TaleEngineTests.cs` | 10 tales; 9 direct sites; containers at lines 26, 77 and 223; `handler.Context` at lines 70, 97, 147, 148, 163, 164 and 178 |
| `tests/SolTechnology.Core.Tale.Tests/TaleHandlerTests.cs` | 3 tales; 7 direct sites; container at line 25; `handler.Context` at lines 80, 81, 130, 131 and 180 |
| `tests/SolTechnology.Core.Tale.Tests/TaleLeaseHeartbeatTests.cs` | 1 tale; direct `handler.Handle(…)` at line 136 |
| `tests/SolTechnology.Core.Tale.Tests/TaleLeaseRenewalTests.cs` | 1 tale |
| `tests/SolTechnology.Core.Tale.Tests/TaleTerminalStatusTests.cs` | 1 tale |
| `tests/SolTechnology.Core.Tale.Tests/TypedErrorAndLifecycleTests.cs` | 2 tales; container at line 27 (`ActivatorUtilities` at line 60, whose result is then `Handle`d) |

## Changes
- Tale declarations:
  - `XTale(IServiceProvider sp, ILogger<XTale> logger) : TaleHandler<I, C, O>(sp, logger)` becomes `XTale : Tale<I, C, O>` with no constructor;
  - a tale whose `Tell()` uses the logger keeps `(ILogger<XTale> logger)` only;
  - `ThrowingConstructorTale` keeps a throwing constructor, `public ThrowingConstructorTale() => throw new InvalidOperationException(Secret);`. Without it `Start_HandlerThrows_BodyHasNoExceptionMessage` gets a successful start instead of the `BadRequestObjectResult` it asserts;
  - `Tell()` bodies stay unchanged.
- Direct runs:
  - `new XTale(sp, logger).Handle(input)` becomes `new TaleRunner(sp).Run(new XTale(), input)`, using the internal constructor through `InternalsVisibleTo`;
  - a tale created with `ActivatorUtilities.CreateInstance<XTale>(sp)` keeps that creation, and its `Handle` call becomes `new TaleRunner(sp).Run(handler, input)`;
  - where the test reads the context: `var context = new C { Input = input };` then `await new TaleRunner(sp).Run(new XTale(), context, null, TaleRunOptions.Direct, CancellationToken.None)`, and assert on `context` instead of `handler.Context`. In `Chapter_ReceivesRunToken_AndCancellationStopsInFlightWork` the run is started, then cancelled, then awaited; keep that order with the context-taking overload.
- Hand-built containers stay hand-built. Do not replace them with `AddSolTale`: the scan would register the public `UnregisteredChapter` (`TaleEngineTests.cs:482`), which `TaleEngine_ShouldNotExecuteChapter_WhenNotRegisteredInDI` needs to be absent. Where the container serves `TaleManager` or `ActivatorUtilities`, nothing more is needed (the tale has no framework parameter).
- Keep test class and test names. `TaleHandlerTests` keeps its file and class name; renaming it is cosmetic churn.
- Keep the `[TestCase]` / data sources and the assertions themselves.

## Acceptance criteria
- [ ] `grep -rn "TaleHandler<" tests/SolTechnology.Core.Tale.Tests --include=*.cs` returns nothing.
- [ ] `grep -rnE "IServiceProvider (sp|serviceProvider)," tests/SolTechnology.Core.Tale.Tests --include=*.cs` returns nothing (45 lines before the step).
- [ ] `grep -rn "\.Handle(" tests/SolTechnology.Core.Tale.Tests --include=*.cs` matches no tale call.
- [ ] `dotnet test tests/SolTechnology.Core.Tale.Tests` passes with the same test count as before the step.
- [ ] `dotnet build SolTechnology.Core.slnx --no-incremental` succeeds with no new warning.

## Open questions
- none

## Deviations
