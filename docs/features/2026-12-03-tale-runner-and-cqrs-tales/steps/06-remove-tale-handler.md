---
spec: 2026-12-03-tale-runner-and-cqrs-tales
step: 06
status: to-do
---

# Step 06: Remove `TaleHandler`

## Summary
Delete the temporary `TaleHandler` shim now that no in-repo caller uses it, and sweep the remaining
XML documentation and messages that name it. This is the breaking removal the owner confirmed
("wywal całkiem", Q4); there is no `[Obsolete]` stage. Log templates and the log scope key that say
`TaleHandler` stay, because they are observable log contracts (Guide §15, report-only).

## Affected components
- `src/SolTechnology.Core.Tale/TaleHandler.cs` — DELETE.
- `src/SolTechnology.Core.Tale/ModuleInstaller.cs` — EDIT — XML `<remarks>` (line 27) names `Tale{TInput,TContext,TOutput}`.
- `src/SolTechnology.Core.Tale/Builder/TaleBuilder.cs` — EDIT — exception text (line 16): "is not a tale (Tale<TInput, TContext, TOutput>)".
- `src/SolTechnology.Core.Tale/Builder/ITaleBuilder.cs` — EDIT — XML `typeparam` (line 25).
- `src/SolTechnology.Core.Tale/Api/TaleController.Responses.cs` — EDIT — response text (line 35): "is not a tale (Tale<TInput, TContext, TOutput>)".
- `src/SolTechnology.Core.Tale/TaleOptions.cs` — EDIT — XML (line 49).
- `src/SolTechnology.Core.Tale/Context.cs` — EDIT — XML (line 18): "Set by the runner".
- `src/SolTechnology.Core.Tale/InteractiveChapter.cs` — EDIT — exception text (line 39): "orchestrate through TaleManager/TaleHandler" becomes "orchestrate through TaleManager/ITaleRunner".
- `src/SolTechnology.Core.Tale/Models/TaleInstance.cs` — EDIT — XML (line 18): "Type name of the tale".
- `src/SolTechnology.Core.Tale/TaleHandlerRegistry.cs` — EDIT — XML (line 7) says "tale types"; the type name stays (out of scope).
- `src/SolTechnology.Core.Tale/SolTechnology.Core.Tale.csproj` — EDIT — `<Description>` (line 4): "built from TaleHandler, Chapters and Context" becomes "built from a Tale class, Chapters and Context". This is the nuget.org package description.

## Changes
- Delete `TaleHandler<TInput, TContext, TOutput>` with its constructor, `Context` and both `Handle` overloads.
- Unchanged, by design:
  - the log scope key `["TaleHandler"]` and the placeholder `{TaleHandler}` in `InteractiveChapterInvoker.cs:96`;
  - `TaleHandlerRegistry`, `ExposeOverHttp<THandler>` and the `TaleManager` type-parameter names.
  Record them as follow-ups in step 10.
- Remove usings that the deletion leaves unused.

## Acceptance criteria
- [ ] `grep -rn "TaleHandler<\|TaleHandler{" src tests sample-tale-code-apps --include=*.cs` returns nothing.
- [ ] `grep -rn "TaleHandler" src/SolTechnology.Core.Tale --include=*.cs` matches only `TaleHandlerRegistry`, the log scope key and the log placeholder.
- [ ] `grep -n "TaleHandler" src/SolTechnology.Core.Tale/SolTechnology.Core.Tale.csproj` returns nothing.
- [ ] `dotnet build SolTechnology.Core.slnx --no-incremental` succeeds with no new warning.
- [ ] `dotnet test tests/SolTechnology.Core.Tale.Tests` passes.
- [ ] `dotnet pack src/SolTechnology.Core.Tale/SolTechnology.Core.Tale.csproj -c Release -p:EnablePackageValidation=true -p:PackageValidationBaselineVersion=2.0.0 -p:ApiCompatGenerateSuppressionFile=true` lists only:
  - the removal of `TaleHandler<,,>` and its members;
  - the changed `TaleManager.StartStory` / `ResumeStory` constraints.
  Paste the list into Deviations, and delete the generated `CompatibilitySuppressions.xml` (not committed).

## Open questions
- none

## Deviations
