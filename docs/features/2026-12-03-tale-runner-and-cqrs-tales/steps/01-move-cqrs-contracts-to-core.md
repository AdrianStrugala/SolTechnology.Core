---
spec: 2026-12-03-tale-runner-and-cqrs-tales
step: 01
status: to-do
---

# Step 01: Move the CQRS request and handler contracts into `SolTechnology.Core`

## Summary
Move the seven request and handler contracts from the `SolTechnology.Core.CQRS` assembly into the
`SolTechnology.Core` assembly, keeping namespace `SolTechnology.Core.CQRS`, and forward them from
CQRS with `[TypeForwardedTo]`. Tale can then register mediator adapters without referencing CQRS,
and existing CQRS consumers stay source and binary compatible. No behaviour changes.

## Affected components
- `src/SolTechnology.Core/CQRS/IQuery.cs` — NEW — moved from `src/SolTechnology.Core.CQRS/IQuery.cs`.
- `src/SolTechnology.Core/CQRS/ICommand.cs` — NEW — moved (`ICommand`, `ICommand<TResult>`).
- `src/SolTechnology.Core/CQRS/IQueryHandler.cs` — NEW — moved.
- `src/SolTechnology.Core/CQRS/ICommandHandler.cs` — NEW — moved (`ICommandHandler<>`, `ICommandHandler<,>`).
- `src/SolTechnology.Core/CQRS/Nothing.cs` — NEW — moved; keep the `//I'm just void. Or nothing` comment (Guide §9.10 joke exception).
- `src/SolTechnology.Core.CQRS/IQuery.cs`, `ICommand.cs`, `IQueryHandler.cs`, `ICommandHandler.cs`, `Nothing.cs` — DELETE.
- `src/SolTechnology.Core.CQRS/TypeForwards.cs` — NEW — 7 `[assembly: TypeForwardedTo(typeof(…))]` attributes.
- `src/SolTechnology.Core/SolTechnology.Core.csproj` — EDIT — `Description` adds "and the CQRS request and handler contracts (IQuery, ICommand, IQueryHandler, ICommandHandler)".
- `tests/SolTechnology.Core.CQRS.Tests/Registration/TypeForwardTests.cs` — NEW — test below.

## Changes
- Move the files with `git mv`, so history follows them. Content, namespace, XML docs and nullability annotations stay byte-identical apart from the path.
- `TypeForwards.cs`: `using System.Runtime.CompilerServices;`, then one line each for `typeof(IQuery<>)`, `typeof(ICommand)`, `typeof(ICommand<>)`, `typeof(IQueryHandler<,>)`, `typeof(ICommandHandler<>)`, `typeof(ICommandHandler<,>)`, `typeof(Nothing)`.
- `IEvent`, `IEventHandler<>`, `IEventPublisher`, `IEventDispatcher`, `IMediator`, `IPipelineBehavior<,>` and `CQRSOptions` stay in CQRS.
- No change to `ModuleInstaller.cs`, `Internal/*` or `PipelineBehaviors/*`. They compile against the moved types, and their `typeof(…)` equality checks see one definition.
- `SolTechnology.Core` keeps zero package dependencies. The moved types use only the BCL and `Result`.
- Test (NUnit, FluentAssertions, AAA): `CQRSAssembly_ForwardsEveryMovedContract_ToCore`. `typeof(IMediator).Assembly.GetForwardedTypes()` contains exactly the 7 types, and each type's `Assembly` is `typeof(Result).Assembly`. Removing a forwarder breaks binary compatibility but no in-repo build, so this test is the only guard.

## Acceptance criteria
- [ ] `dotnet build SolTechnology.Core.slnx --no-incremental` succeeds with no new warning. Hangfire and DreamTravel compile unchanged.
- [ ] `dotnet test tests/SolTechnology.Core.CQRS.Tests`, `dotnet test tests/SolTechnology.Core.Hangfire.Tests` and `dotnet test tests/SolTechnology.Core.Tests` pass.
- [ ] `dotnet pack src/SolTechnology.Core.CQRS/SolTechnology.Core.CQRS.csproj -c Release -p:EnablePackageValidation=true -p:PackageValidationBaselineVersion=2.0.0` reports no `CP0001` for the moved types. If ApiCompat cannot follow the forwards, record its output in Deviations and rely on the next check; do not commit a suppression file without the owner's approval.
- [ ] Binary compatibility, checked manually in a scratch folder outside the repository and not committed:
  - a console app referencing `SolTechnology.Core.CQRS` 2.0.0 from nuget.org sends a query and a command through `IMediator`;
  - with the built 2.1 `SolTechnology.Core.dll` and `SolTechnology.Core.CQRS.dll` copied over its output, without recompiling, both still dispatch;
  - record the result in Deviations.
- [ ] `dotnet pack src/SolTechnology.Core/SolTechnology.Core.csproj -c Release -p:EnablePackageValidation=true -p:PackageValidationBaselineVersion=2.0.0` reports no error (additions only).

## Open questions
- none

## Deviations
