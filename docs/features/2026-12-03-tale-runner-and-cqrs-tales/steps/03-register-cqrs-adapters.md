---
spec: 2026-12-03-tale-runner-and-cqrs-tales
step: 03
status: to-do
---

# Step 03: Register CQRS adapters for query and command tales

## Summary
Make `AddSolTale` register an internal `IQueryHandler` / `ICommandHandler` adapter for every tale
whose input is a query or a command, so that `IMediator` reaches the tale without a hand-written
interface. The adapters call `ITaleRunner`. A query or command whose result type differs from the
tale's output fails at registration, not at the first `Send`. The void command (`ICommand`) maps the
tale's result to a plain `Result`.

## Affected components
- `src/SolTechnology.Core.Tale/Adapters/TaleQueryHandler.cs` — NEW — `internal sealed class TaleQueryHandler<TTale, TQuery, TContext, TResult> : IQueryHandler<TQuery, TResult>`.
- `src/SolTechnology.Core.Tale/Adapters/TaleCommandHandler.cs` — NEW — `internal sealed class TaleCommandHandler<TTale, TCommand, TContext, TResult> : ICommandHandler<TCommand, TResult>` and `internal sealed class TaleVoidCommandHandler<TTale, TCommand, TContext, TOutput> : ICommandHandler<TCommand>`.
- `src/SolTechnology.Core.Tale/Adapters/TaleMediatorAdapters.cs` — NEW — `internal static class TaleMediatorAdapters` with `Register(IServiceCollection services, Type taleType)`. The name avoids `TaleHandler`, which step 06's grep reserves for `TaleHandlerRegistry` and the log contracts.
- `src/SolTechnology.Core.Tale/ModuleInstaller.cs` — EDIT — for each scanned tale, call `TaleMediatorAdapters.Register(services, type)`; XML `<remarks>` describes adapters, the mismatch exception, the duplicate-tale exception, the hand-written-handler precedence and the mixed-version guard (premortem M1, M5).
- `tests/SolTechnology.Core.Tale.Tests/SolTechnology.Core.Tale.Tests.csproj` — EDIT — `<ProjectReference Include="..\..\src\SolTechnology.Core.CQRS\SolTechnology.Core.CQRS.csproj" />` (test-only; `IMediator` and `AddSolCQRS`).
- `tests/SolTechnology.Core.Tale.Tests/Adapters/MediatorTaleTests.cs` — NEW — tests below.
- `tests/SolTechnology.Core.Tale.Tests/Adapters/MediatorTaleFixtures.cs` — NEW — query, command and void-command inputs, contexts, chapters, a validator, the tales, and two `internal` tales for the throw cases (a mismatched query result; an input implementing only `ICommand<Nothing>`).

## Changes
- `TaleMediatorAdapters.Register` (decision D7):
  - return without registering when `taleType.ContainsGenericParameters` (an open generic tale cannot close an adapter);
  - read `TInput`, `TContext` and `TOutput` from the tale's `Tale<,,>` base type;
  - for each interface of `TInput` (close every adapter with `MakeGenericType`):
    - `IQuery<X>` with `X == TOutput`: `services.TryAddEnumerable(ServiceDescriptor.Transient(typeof(IQueryHandler<TInput, TOutput>), typeof(TaleQueryHandler<T, TInput, TContext, TOutput>)))`;
    - `ICommand<X>` with `X == typeof(Nothing)` and `typeof(ICommand).IsAssignableFrom(TInput)`: `ICommandHandler<TInput>` → `TaleVoidCommandHandler<…>`. An input that implements `ICommand<Nothing>` but not `ICommand` falls to the mismatch branch, because `ICommandHandler<TCommand>` requires `TCommand : ICommand` and `MakeGenericType` would throw an unrelated `ArgumentException`;
    - `ICommand<X>` with `X == TOutput`: `ICommandHandler<TInput, TOutput>` → `TaleCommandHandler<…>`;
    - `IQuery<X>` or `ICommand<X>` otherwise: `throw new InvalidOperationException($"Tale [{T.Name}] reads [{TInput.Name}], which expects [{X.Name}], but tells [{TOutput.Name}]. Make the tale's output [{X.Name}] or change the request.")`.
  - The exception is thrown inside `AddSolTale`, so the host fails at start.
- Premortem mitigation M1 (step 00, scenarios 1 and 2): one handler per request, decided at registration. Before adding each adapter, look at the existing non-keyed descriptors for the same service type (filter `!d.IsKeyedService` first; `ServiceDescriptor.ImplementationType` throws on a keyed descriptor):
  - the same closed adapter type is already there: no-op (`TryAddEnumerable` idempotency, as today);
  - an adapter for a **different** tale is already there (its `ImplementationType` is a closed `TaleQueryHandler<,,,>`, `TaleCommandHandler<,,,>` or `TaleVoidCommandHandler<,,,>`): `throw new InvalidOperationException` naming both tales and the request type ("Tales [A] and [B] both read [Q]; one tale serves each query or command. Give one of them its own input.");
  - any other registration (a hand-written handler, a factory or an instance): skip the adapter; the explicit handler serves `IMediator`. When `AddSolCQRS` runs after `AddSolTale`, the hand-written handler is registered last and also wins, so the rule holds in both call orders.
  - The mismatch check above still runs first and still throws; the owner's fail-fast decision is unchanged.
  - Side effect in this repository: between this step and step 05, `CalculateBestPathTale` still implements `IQueryHandler` and `DreamTravel.Queries/ModuleInstaller.cs` calls `AddSolCQRS` before `AddSolTale`, so no adapter is added for it until step 05 removes the interface. Behaviour is the same either way (both paths run the tale through the runner).
- Premortem mitigation M5 (step 00, scenario 7): mixed-version guard. If an interface of `TInput` has the full name of a moved contract (`SolTechnology.Core.CQRS.IQuery`1`, `SolTechnology.Core.CQRS.ICommand`1` or `SolTechnology.Core.CQRS.ICommand`) but its assembly is not `typeof(IQuery<>).Assembly`, throw `InvalidOperationException`: "[{TInput}] implements [{name}] from [{assembly full name}], a SolTechnology.Core.CQRS older than 2.1. Upgrade every SolTechnology.Core.* package to the same version." Without the guard, a 2.0 `SolTechnology.Core.CQRS` next to a 2.1 `SolTechnology.Core` silently gets no adapter, and the first `Send` fails with a misleading "register its assembly" message.
- Adapters (decision D8): primary constructor `(TTale tale, ITaleRunner runner)` and `Handle(request, ct) => runner.Run(tale, request, ct)`. The void adapter returns `result.IsSuccess ? Result.Success() : Result.Fail(result.Error!)`.
- Folder `Adapters/` (namespace `SolTechnology.Core.Tale.Adapters`), not `CQRS/`. A `SolTechnology.Core.Tale.CQRS` namespace would shadow `SolTechnology.Core.CQRS` when Tale code uses the name `CQRS` unqualified.
- Adapters are internal with public constructors, which MS DI can activate. `TTale` is resolved through the transient tale registration that `AddSolTale` already adds.
- No change to `SolTechnology.Core.CQRS`. The mediator resolves `IQueryHandler<TQuery, TResult>` from the request scope, regardless of who registered it.
- `ModuleInstaller.cs` is a premortem trigger (step 00).

## Acceptance criteria
- [ ] `dotnet build SolTechnology.Core.slnx --no-incremental` succeeds with no new warning.
- [ ] `dotnet test tests/SolTechnology.Core.Tale.Tests` passes, including the new tests (NUnit, FluentAssertions, AAA).
  - Container for all of them: `AddLogging()`, `AddSolCQRS(o => o.RegisterQueriesFromAssembly(asm).RegisterCommandsFromAssembly(asm))` and `AddSolTale(assemblies: asm)`, built with `new ServiceProviderOptions { ValidateScopes = true }`, and `IMediator` resolved from a created scope. No `ValidateOnBuild`: the test-assembly scan registers public chapters with dependencies these tests do not register (see step 02).
  - `Send_QueryTale_ReturnsTaleOutput`.
  - `Send_InvalidQuery_FailsValidation_AndSkipsChapters`: a `ValidationError`, and a chapter counter stays `0`.
  - `Send_CommandTale_ReturnsTaleOutput` (`ICommand<TResult>`).
  - `[TestCase(true)] [TestCase(false)] Send_VoidCommandTale_MapsTaleResultToResult`: success maps to `Result.Success()`; a failing chapter's error is returned as `Result.Error`.
  - `Register_QueryResultDiffersFromTaleOutput_ThrowsNamingBothTypes`: `TaleMediatorAdapters.Register(services, typeof(MismatchedTale))` through `InternalsVisibleTo`. `MismatchedTale` is `internal`, so the `GetExportedTypes()` scan in the other tests never sees it.
  - `Register_InputImplementsOnlyCommandOfNothing_ThrowsMismatch`: an `internal` tale whose input implements `ICommand<Nothing>` but not `ICommand` gets the mismatch `InvalidOperationException`, not an `ArgumentException`.
  - `AddSolTale_CalledTwice_RegistersEachAdapterOnce`.
  - Premortem M1 (fixtures `internal`, registered by calling `TaleMediatorAdapters.Register` and `services.AddTransient<IQueryHandler<…>, …>()` directly, with a request type no other test uses, so the assembly scans in the other tests never see them):
    - `Register_TwoTalesReadTheSameQuery_ThrowsNamingBothTales`;
    - `Register_HandWrittenHandlerRegisteredFirst_SkipsAdapter_AndHandWrittenHandlerServes`;
    - `Register_HandWrittenHandlerRegisteredAfter_HandWrittenHandlerServes`;
    - `Register_KeyedHandlerForTheSameQuery_DoesNotThrow_AndAddsAdapter`.
  - Premortem M5: `Register_InputImplementsContractFromAnotherAssembly_ThrowsUpgradeTogether`. Build the foreign contract with `System.Reflection.Emit` (a dynamic assembly named `SolTechnology.Core.CQRS` defining the interface `SolTechnology.Core.CQRS.IQuery`1` and a class implementing it); test the guard on that input type directly if a full tale fixture over a dynamic type is impractical.
  - CQRS checklist (cancellation on the boundary): `Send_CancelledToken_ReachesTheTaleChapter` for the query adapter and the void-command adapter.
- [ ] `dotnet test tests/SolTechnology.Core.CQRS.Tests` still passes.

## Open questions
- none

## Deviations
